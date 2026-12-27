using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using GeoWork.Cad.Ribbon;
using GeoWork.Cad.Services;
using GeoWork.Core.Database;
using GeoWork.Core.Models;
using GeoWork.UI.Views;

[assembly: ExtensionApplication(typeof(GeoWork.Cad.GeoWorkApp))]
[assembly: CommandClass(typeof(GeoWork.Cad.GeoWorkApp))]

namespace GeoWork.Cad
{
    public sealed class GeoWorkApp : IExtensionApplication
    {
        private static readonly Guid PaletteGuid = new Guid("C7B4E219-45A1-4F3C-9E20-202200000001");
        private static PaletteSet _paletteSet;
        private static GeoWorkPaletteControl _paletteControl;
        private static readonly WorkspaceState State = new WorkspaceState();
        private static readonly ControleVerticesRepository Repo = new ControleVerticesRepository();
        private static readonly VertexCadService VertexService = new VertexCadService(Repo);
        private static readonly PerimeterCadService PerimeterService = new PerimeterCadService(Repo, VertexService);

        public void Initialize()
        {
            GeoWorkRibbonBuilder.EnsureRibbon(OpenPaletteAtStage);
            VertexService.SincronizarEstado(State);
        }

        public void Terminate()
        {
            if (_paletteSet != null)
            {
                _paletteSet.Dispose();
                _paletteSet = null;
            }
        }

        [CommandMethod("GEOWORK")]
        public void ShowGeoWorkCommand()
        {
            GeoWorkRibbonBuilder.EnsureRibbon(OpenPaletteAtStage);
            VertexService.SincronizarEstado(State);
            OpenPaletteAtStage(State.EtapaAtiva);
        }

        [CommandMethod("GWVERTICE")]
        public void InserirVerticeContinuoCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var tipoOpts = new PromptKeywordOptions("\nTipo de vértice SIGEF [M/P/V] <M>: ", "M P V")
            {
                AllowNone = true
            };
            var tipoRes = ed.GetKeywords(tipoOpts);
            if (tipoRes.Status != PromptStatus.OK && tipoRes.Status != PromptStatus.None) return;

            var tipo = tipoRes.Status == PromptStatus.None ? "M" : tipoRes.StringResult;

            while (true)
            {
                var ptOpts = new PromptPointOptions($"\nClique o ponto para vértice {tipo} (ESC para encerrar): ")
                {
                    AllowNone = true
                };
                var ptRes = ed.GetPoint(ptOpts);
                if (ptRes.Status != PromptStatus.OK) break;

                var inserido = VertexService.InserirVertice(doc, State, tipo, ptRes.Value.X, ptRes.Value.Y, ptRes.Value.Z);
                ed.WriteMessage($"\nInserido {inserido.Codigo} em E={inserido.Este} N={inserido.Norte}");
            }
        }

                [CommandMethod("GWIMPORTAR")]
        public void ImportarCsvRtkCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var fileOpts = new PromptOpenFileOptions("\nSelecione o arquivo CSV/TXT ou nuvem RTK")
            {
                Filter = "Arquivos de pontos (*.csv;*.txt)|*.csv;*.txt|Todos os arquivos (*.*)|*.*"
            };
            var fileRes = ed.GetFileNameForOpen(fileOpts);
            if (fileRes.Status != PromptStatus.OK) return;

            var tipoOpts = new PromptKeywordOptions("\nTipo padrão quando não informado [M/P/V] <M>: ", "M P V")
            {
                AllowNone = true
            };
            var tipoRes = ed.GetKeywords(tipoOpts);
            if (tipoRes.Status != PromptStatus.OK && tipoRes.Status != PromptStatus.None) return;
            var tipoPadrao = tipoRes.Status == PromptStatus.None ? "M" : tipoRes.StringResult;

            var leitura = GeoWork.Core.Importers.CsvRtkImporter.LerArquivo(fileRes.StringResult, tipoPadrao);
            if (leitura.Pontos.Count == 0)
            {
                ed.WriteMessage("\nNenhum ponto válido encontrado no arquivo.");
                return;
            }

            var qtd = VertexService.InserirLote(doc, State, leitura.Pontos);
            ed.WriteMessage($"\nImportados {qtd} pontos (avisos: {leitura.Avisos.Count}).");
        }

                [CommandMethod("GWZOOM")]
        public void ZoomPontosCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var codigoOpts = new PromptStringOptions("\nCódigo do vértice para focar (ou ENTER para enquadrar todos os pontos UTM): ")
            {
                AllowSpaces = false
            };
            var res = ed.GetString(codigoOpts);
            if (res.Status != PromptStatus.OK) return;

            var filtro = (res.StringResult ?? string.Empty).Trim().ToUpperInvariant();
            double minX = double.MaxValue, minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;
            int encontrados = 0;

            foreach (var v in State.Vertices)
            {
                if (!double.TryParse(v.Este, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) ||
                    !double.TryParse(v.Norte, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(filtro))
                {
                    if (!string.Equals(v.Codigo, filtro, StringComparison.OrdinalIgnoreCase)) continue;
                }
                else if (x < 50000.0 && y < 50000.0)
                {
                    // Ignora pontos de teste locais quando há nuvem UTM no mesmo desenho
                    continue;
                }

                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
                encontrados++;
            }

            if (encontrados == 0)
            {
                ed.WriteMessage("\nNenhum ponto correspondente encontrado.");
                return;
            }

            double largura = Math.Max(40.0, (maxX - minX) * 1.25);
            double altura = Math.Max(40.0, (maxY - minY) * 1.25);
            var centro = new Autodesk.AutoCAD.Geometry.Point2d((minX + maxX) * 0.5, (minY + maxY) * 0.5);

            using (var view = ed.GetCurrentView())
            {
                view.CenterPoint = centro;
                view.Width = largura;
                view.Height = altura;
                ed.SetCurrentView(view);
            }

            ed.WriteMessage($"\nEnquadrado(s) {encontrados} ponto(s).");
        }


                [CommandMethod("GWDELETAR")]
        public void DeletarVerticesCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var selTabela = _paletteControl?.SelectedVertices;
            var codigos = new System.Collections.Generic.List<string>();

            if (selTabela != null && selTabela.Count > 0)
            {
                var usoOpts = new PromptKeywordOptions(
                    $"\n{selTabela.Count} vértice(s) na tabela [Usar/Mapa/Todos] <Usar>: ",
                    "Usar Mapa Todos")
                { AllowNone = true };
                var usoRes = ed.GetKeywords(usoOpts);
                if (usoRes.Status != PromptStatus.OK && usoRes.Status != PromptStatus.None) return;

                var escolha = usoRes.Status == PromptStatus.None ? "Usar" : usoRes.StringResult;
                if (escolha == "Todos")
                {
                    var todos = VertexService.RemoverVerticesDoDesenho(doc);
                    ed.WriteMessage($"\n{todos} bloco(s) removido(s) do desenho.");
                    return;
                }
                if (escolha == "Usar")
                {
                    foreach (var row in selTabela)
                        if (!string.IsNullOrWhiteSpace(row.Codigo))
                            codigos.Add(row.Codigo.Trim().ToUpperInvariant());
                }
            }

            if (codigos.Count == 0)
            {
                var filtro = new SelectionFilter(new[]
                {
                    new Autodesk.AutoCAD.DatabaseServices.TypedValue((int)Autodesk.AutoCAD.DatabaseServices.DxfCode.Start, "INSERT"),
                    new Autodesk.AutoCAD.DatabaseServices.TypedValue((int)Autodesk.AutoCAD.DatabaseServices.DxfCode.LayerName, $"{VertexCadService.LayerM},{VertexCadService.LayerP},{VertexCadService.LayerV}")
                });
                var selOpts = new PromptSelectionOptions
                {
                    MessageForAdding = "\nClique ou arraste para selecionar vértices no mapa (ENTER confirma): "
                };
                var selRes = ed.GetSelection(selOpts, filtro);
                if (selRes.Status != PromptStatus.OK || selRes.Value == null) return;

                foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId objId in selRes.Value.GetObjectIds())
                {
                    var cod = VertexService.ObterCodigoDoBloco(doc, objId);
                    if (!string.IsNullOrWhiteSpace(cod)) codigos.Add(cod);
                }
            }

            if (codigos.Count == 0) return;

            var qtd = VertexService.ExcluirVerticesSelecionados(doc, State, codigos);
            ed.WriteMessage($"\n{qtd} vértice(s) removido(s) (M:{State.ContadorM} P:{State.ContadorP} V:{State.ContadorV}).");
        }

        [CommandMethod("GWZERAR")]
        public void ZerarContadorCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            VertexService.ZerarCredenciado(State);
            doc?.Editor.WriteMessage($"\nContadores e registros de '{State.Credenciado}' zerados no banco.");
        }

                        [CommandMethod("GWEDITAR")]
        public void EditarVerticeCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var selecionadoTabela = _paletteControl?.SelectedVertex?.Codigo;
            string codigoAlvo = null;

            if (!string.IsNullOrWhiteSpace(selecionadoTabela))
            {
                var usoOpts = new PromptKeywordOptions(
                    $"\nVértice selecionado na tabela: {selecionadoTabela} [Usar/Mapa/Digitar] <Usar>: ",
                    "Usar Mapa Digitar")
                {
                    AllowNone = true
                };
                var usoRes = ed.GetKeywords(usoOpts);
                if (usoRes.Status != PromptStatus.OK && usoRes.Status != PromptStatus.None) return;

                var escolha = usoRes.Status == PromptStatus.None ? "Usar" : usoRes.StringResult;
                if (escolha == "Usar")
                {
                    codigoAlvo = selecionadoTabela.Trim().ToUpperInvariant();
                }
                else if (escolha == "Digitar")
                {
                    codigoAlvo = SolicitarCodigoDigitado(ed);
                }
            }

            if (string.IsNullOrWhiteSpace(codigoAlvo))
            {
                var entOpts = new PromptEntityOptions("\nClique no bloco do vértice no mapa [Digitar]: ");
                entOpts.SetRejectMessage("\nSelecione um bloco de vértice M, P ou V.");
                entOpts.AddAllowedClass(typeof(Autodesk.AutoCAD.DatabaseServices.BlockReference), exactMatch: false);
                entOpts.Keywords.Add("Digitar");

                var entRes = ed.GetEntity(entOpts);
                if (entRes.Status == PromptStatus.Keyword && entRes.StringResult == "Digitar")
                {
                    codigoAlvo = SolicitarCodigoDigitado(ed);
                }
                else if (entRes.Status == PromptStatus.OK)
                {
                    codigoAlvo = VertexService.ObterCodigoDoBloco(doc, entRes.ObjectId);
                    if (string.IsNullOrWhiteSpace(codigoAlvo))
                    {
                        ed.WriteMessage("\nO bloco selecionado não pertence aos layers GW_VERTICE_M/P/V.");
                        return;
                    }
                }
                else
                {
                    return;
                }
            }

            if (string.IsNullOrWhiteSpace(codigoAlvo)) return;

            var tipoOpts = new PromptKeywordOptions($"\nNovo tipo para {codigoAlvo} [M/P/V] <M>: ", "M P V")
            {
                AllowNone = true
            };
            var tipoRes = ed.GetKeywords(tipoOpts);
            if (tipoRes.Status != PromptStatus.OK && tipoRes.Status != PromptStatus.None) return;

            var novoTipo = tipoRes.Status == PromptStatus.None ? "M" : tipoRes.StringResult;

            try
            {
                var codigoFinal = VertexService.AlterarTipoVerticeERenumerar(doc, State, codigoAlvo, novoTipo);
                ed.WriteMessage($"\n{codigoAlvo} alterado para {codigoFinal}. Sequências reajustadas (M:{State.ContadorM} P:{State.ContadorP} V:{State.ContadorV}).");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\nErro ao editar vértice: {ex.Message}");
            }
        }

        private static string SolicitarCodigoDigitado(Editor ed)
        {
            var codOpts = new PromptStringOptions("\nCódigo do vértice (ex: KLKM-P-0002): ")
            {
                AllowSpaces = false
            };
            var codRes = ed.GetString(codOpts);
            return codRes.Status == PromptStatus.OK
                ? codRes.StringResult?.Trim().ToUpperInvariant()
                : null;
        }

                        [CommandMethod("GWPERIMETRO")]
        public void FecharPerimetroCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var origem = new System.Collections.Generic.List<VertexRow>();
            var sel = _paletteControl?.SelectedVertices;

            if (sel != null && sel.Count >= 3)
            {
                origem.AddRange(sel);
            }
            else
            {
                var modoOpts = new PromptKeywordOptions("\nVértices para fechar o polígono [Mapa/Todos] <Mapa>: ", "Mapa Todos")
                { AllowNone = true };
                var modoRes = ed.GetKeywords(modoOpts);
                if (modoRes.Status != PromptStatus.OK && modoRes.Status != PromptStatus.None) return;

                var modo = modoRes.Status == PromptStatus.None ? "Mapa" : modoRes.StringResult;
                if (modo == "Todos")
                {
                    origem.AddRange(State.Vertices);
                }
                else
                {
                    var filtro = new SelectionFilter(new[]
                    {
                        new Autodesk.AutoCAD.DatabaseServices.TypedValue((int)Autodesk.AutoCAD.DatabaseServices.DxfCode.Start, "INSERT"),
                        new Autodesk.AutoCAD.DatabaseServices.TypedValue((int)Autodesk.AutoCAD.DatabaseServices.DxfCode.LayerName, $"{VertexCadService.LayerM},{VertexCadService.LayerP},{VertexCadService.LayerV}")
                    });
                    var selOpts = new PromptSelectionOptions
                    {
                        MessageForAdding = "\nClique ou arraste a caixa sobre os vértices deste polígono (ENTER confirma): "
                    };
                    var selRes = ed.GetSelection(selOpts, filtro);
                    if (selRes.Status != PromptStatus.OK || selRes.Value == null) return;

                    var codSet = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId id in selRes.Value.GetObjectIds())
                    {
                        var cod = VertexService.ObterCodigoDoBloco(doc, id);
                        if (!string.IsNullOrWhiteSpace(cod)) codSet.Add(cod);
                    }
                    foreach (var row in State.Vertices)
                        if (codSet.Contains(row.Codigo)) origem.Add(row);
                }
            }

            try
            {
                var res = PerimeterService.FecharPerimetroECalcular(doc, State, origem);
                double ha = res.AreaM2 / 10000.0;
                ed.WriteMessage($"\nPolígono fechado ({res.Vertices} vértices) | Área: {res.AreaM2:F2} m² ({ha:F4} ha) | Perímetro: {res.PerimetroM:F2} m.");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\nErro ao fechar polígono: {ex.Message}");
            }
        }

        [CommandMethod("GWOFFSET")]
        public void OffsetFaixaCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var modoOpts = new PromptKeywordOptions("\nOrigem do offset [Vertices/Polilinha] <Vertices>: ", "Vertices Polilinha")
            { AllowNone = true };
            var modoRes = ed.GetKeywords(modoOpts);
            if (modoRes.Status != PromptStatus.OK && modoRes.Status != PromptStatus.None) return;
            var modo = modoRes.Status == PromptStatus.None ? "Vertices" : modoRes.StringResult;

            if (modo == "Polilinha")
            {
                var entOpts = new PromptEntityOptions("\nSelecione a polilinha do perímetro ou eixo: ");
                entOpts.SetRejectMessage("\nSelecione uma polilinha (LWPOLYLINE).");
                entOpts.AddAllowedClass(typeof(Autodesk.AutoCAD.DatabaseServices.Polyline), exactMatch: true);
                var entRes = ed.GetEntity(entOpts);
                if (entRes.Status != PromptStatus.OK) return;

                var dPol = ed.GetDouble(new PromptDoubleOptions("\nDistância do offset em metros (negativa inverte lado): ") { AllowZero = false, AllowNegative = true });
                if (dPol.Status != PromptStatus.OK) return;

                var qtdPol = PerimeterService.GerarOffsetComVerticesV(doc, State, entRes.ObjectId, dPol.Value);
                ed.WriteMessage($"\nFaixa gerada com {qtdPol} vértice(s) V.");
                return;
            }

            var escolhidos = new System.Collections.Generic.List<VertexRow>();
            var selTab = _paletteControl?.SelectedVertices;
            if (selTab != null && selTab.Count >= 2)
            {
                escolhidos.AddRange(selTab);
            }
            else
            {
                var filtro = new SelectionFilter(new[]
                {
                    new Autodesk.AutoCAD.DatabaseServices.TypedValue((int)Autodesk.AutoCAD.DatabaseServices.DxfCode.Start, "INSERT"),
                    new Autodesk.AutoCAD.DatabaseServices.TypedValue((int)Autodesk.AutoCAD.DatabaseServices.DxfCode.LayerName, $"{VertexCadService.LayerM},{VertexCadService.LayerP},{VertexCadService.LayerV}")
                });
                var selRes = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nArraste a caixa de seleção sobre os vértices (ENTER confirma): " }, filtro);
                if (selRes.Status != PromptStatus.OK || selRes.Value == null) return;

                var codSet = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId id in selRes.Value.GetObjectIds())
                {
                    var cod = VertexService.ObterCodigoDoBloco(doc, id);
                    if (!string.IsNullOrWhiteSpace(cod)) codSet.Add(cod);
                }
                foreach (var row in State.Vertices)
                    if (codSet.Contains(row.Codigo)) escolhidos.Add(row);
            }

            if (escolhidos.Count < 2) { ed.WriteMessage("\nSelecione ao menos 2 vértices."); return; }

            var dVert = ed.GetDouble(new PromptDoubleOptions("\nDistância do offset em metros (negativa inverte lado): ") { AllowZero = false, AllowNegative = true });
            if (dVert.Status != PromptStatus.OK) return;

            var qtd = PerimeterService.GerarOffsetPorVerticesSelecionados(doc, State, escolhidos, dVert.Value);
            ed.WriteMessage($"\nLinha e {qtd} vértice(s) V criados (M:{State.ContadorM} P:{State.ContadorP} V:{State.ContadorV}).");
        }

                [CommandMethod("GWDELPERIMETRO")]
        public void DeletarPerimetroCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var entOpts = new PromptEntityOptions("\nClique na polilinha do perímetro para deletar: ");
            entOpts.SetRejectMessage("\nSelecione uma polilinha no layer GW_PERIMETRO.");
            entOpts.AddAllowedClass(typeof(Autodesk.AutoCAD.DatabaseServices.Polyline), exactMatch: true);
            var res = ed.GetEntity(entOpts);
            if (res.Status != PromptStatus.OK) return;

            if (PerimeterService.DeletarPerimetro(doc, res.ObjectId))
                ed.WriteMessage("\nPerímetro removido do desenho.");
            else
                ed.WriteMessage("\nA polilinha selecionada não pertence ao layer GW_PERIMETRO.");
        }

        [CommandMethod("GWDELOFFSET")]
        public void DeletarOffsetCommand()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var entOpts = new PromptEntityOptions("\nClique na linha do offset ou em qualquer vértice V dela: ");
            entOpts.SetRejectMessage("\nSelecione a linha GW_FAIXA_OFFSET ou um vértice V.");
            entOpts.AddAllowedClass(typeof(Autodesk.AutoCAD.DatabaseServices.Polyline), exactMatch: true);
            entOpts.AddAllowedClass(typeof(Autodesk.AutoCAD.DatabaseServices.BlockReference), exactMatch: false);
            var res = ed.GetEntity(entOpts);
            if (res.Status != PromptStatus.OK) return;

            var qtd = PerimeterService.DeletarOffsetEVinculados(doc, State, res.ObjectId);
            ed.WriteMessage($"\nOffset processado: {qtd} vértice(s) V removido(s) junto com a linha.");
        }

        private static void OpenPaletteAtStage(int stage)
        {
            if (_paletteSet == null)
            {
                _paletteSet = new PaletteSet("GeoWork Tools", PaletteGuid)
                {
                    Style = PaletteSetStyles.ShowCloseButton |
                            PaletteSetStyles.ShowAutoHideButton |
                            PaletteSetStyles.ShowPropertiesMenu,
                    DockEnabled = DockSides.Right | DockSides.Left,
                    MinimumSize = new System.Drawing.Size(360, 520)
                };
                _paletteControl = new GeoWorkPaletteControl(State);
                _paletteControl.VertexDoubleClicked += FocarVertice;
                                _paletteControl.CredenciadoSelected += cred =>
                {
                    State.Credenciado = cred;
                    VertexService.SincronizarEstado(State);
                };
                _paletteControl.ActionRequested += cmd =>
                {
                    var doc = Application.DocumentManager.MdiActiveDocument;
                    if (doc != null)
                        doc.SendStringToExecute(cmd + " ", true, false, false);
                };
                _paletteSet.AddVisual("Painel", _paletteControl);
            }

            _paletteControl.SetStage(stage);
            _paletteSet.Visible = true;
            _paletteSet.Dock = DockSides.Right;
        }

        private static void FocarVertice(VertexRow row)
        {
            if (row == null) return;

            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            if (!double.TryParse(row.Este, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) ||
                !double.TryParse(row.Norte, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y))
            {
                return;
            }

            var ed = doc.Editor;
            using (var view = ed.GetCurrentView())
            {
                view.CenterPoint = new Autodesk.AutoCAD.Geometry.Point2d(x, y);
                view.Width = 40.0;
                view.Height = 40.0;
                ed.SetCurrentView(view);
            }

            ed.WriteMessage($"\nFocado {row.Codigo} (E={row.Este}, N={row.Norte}).");
        }

    }
}
