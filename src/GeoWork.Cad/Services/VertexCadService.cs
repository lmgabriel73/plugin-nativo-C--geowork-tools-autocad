using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using GeoWork.Core.Database;
using GeoWork.Core.Models;

namespace GeoWork.Cad.Services
{
    public sealed class VertexCadService
    {
        public const string LayerM = "GW_VERTICE_M";
        public const string LayerP = "GW_VERTICE_P";
        public const string LayerV = "GW_VERTICE_V";

        public const string BlockM = "GW_BLOCO_M";
        public const string BlockP = "GW_BLOCO_P";
        public const string BlockV = "GW_BLOCO_V";

        private static readonly Regex CodigoRegex = new Regex(@"^[A-Z0-9]{4}-([MPV])-(\d+)$", RegexOptions.Compiled);
        private readonly ControleVerticesRepository _repo;

        public VertexCadService(ControleVerticesRepository repo)
        {
            _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        }

        public void GarantirPadroesNoDesenho(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                GarantirLayer(db, tr, LayerM, Color.FromRgb(239, 68, 68));
                GarantirLayer(db, tr, LayerP, Color.FromRgb(56, 189, 248));
                GarantirLayer(db, tr, LayerV, Color.FromRgb(245, 158, 11));

                GarantirBlocoVertice(db, tr, BlockM, LayerM, Color.FromRgb(239, 68, 68));
                GarantirBlocoVertice(db, tr, BlockP, LayerP, Color.FromRgb(56, 189, 248));
                GarantirBlocoVertice(db, tr, BlockV, LayerV, Color.FromRgb(245, 158, 11));

                tr.Commit();
            }
        }

        public VertexRow InserirVertice(
            Document doc,
            WorkspaceState state,
            string tipo,
            double este,
            double norte,
            double altitude = 0.0,
            string confrontante = "")
        {
            var t = (tipo ?? "M").Trim().ToUpperInvariant();
            if (t != "M" && t != "P" && t != "V")
            {
                throw new ArgumentException($"Tipo inválido: {tipo}. Use M, P ou V.", nameof(tipo));
            }

            var codigo = _repo.ReservarProximoCodigo(state.Credenciado, t);
            var match = CodigoRegex.Match(codigo);
            var numero = match.Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 1;

            var row = new VertexRow
            {
                Codigo = codigo,
                Tipo = t,
                Este = este.ToString("F4", CultureInfo.InvariantCulture),
                Norte = norte.ToString("F4", CultureInfo.InvariantCulture),
                Altitude = altitude.ToString("F4", CultureInfo.InvariantCulture),
                Confrontante = confrontante ?? string.Empty
            };

            var db = doc.Database;
            using (doc.LockDocument())
            {
                GarantirPadroesNoDesenho(db);

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var modelSpace = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    var blockName = ObterNomeBloco(t);
                    var layerName = ObterNomeLayer(t);
                    var btr = (BlockTableRecord)tr.GetObject(bt[blockName], OpenMode.ForRead);

                    var br = new BlockReference(new Point3d(este, norte, altitude), btr.ObjectId)
                    {
                        Layer = layerName
                    };

                    modelSpace.AppendEntity(br);
                    tr.AddNewlyCreatedDBObject(br, true);

                    foreach (ObjectId id in btr)
                    {
                        var ent = tr.GetObject(id, OpenMode.ForRead);
                        if (ent is AttributeDefinition attDef && !attDef.Constant)
                        {
                            var attRef = new AttributeReference();
                            attRef.SetAttributeFromBlock(attDef, br.BlockTransform);
                            attRef.TextString = attDef.Tag == "CODIGO" ? codigo : t;
                            br.AttributeCollection.AppendAttribute(attRef);
                            tr.AddNewlyCreatedDBObject(attRef, true);
                        }
                    }

                    var drawOrder = (DrawOrderTable)tr.GetObject(modelSpace.DrawOrderTableId, OpenMode.ForWrite);
                    drawOrder.MoveToTop(new ObjectIdCollection(new[] { br.ObjectId }));

                    tr.Commit();
                }
            }

            _repo.SalvarOuAtualizarVertice(state.Credenciado, row, numero, state.FusoSelecionado);
            SincronizarEstado(state);
            return row;
        }

        public void SincronizarEstado(WorkspaceState state)
        {
            var contadores = _repo.ObterContadores(state.Credenciado);
            state.ContadorM = contadores.M;
            state.ContadorP = contadores.P;
            state.ContadorV = contadores.V;

                        state.OutrosCredenciados.Clear();
            foreach (var outro in _repo.ListarOutrosCredenciados(state.Credenciado))
            {
                state.OutrosCredenciados.Add(outro);
            }

            state.Vertices.Clear();
            foreach (var item in _repo.ListarPorCredenciado(state.Credenciado))
            {
                var _r = item; _r.Este = FormatarDecimalTabela(_r.Este, 4); _r.Norte = FormatarDecimalTabela(_r.Norte, 4); _r.Altitude = FormatarDecimalTabela(_r.Altitude, 3); state.Vertices.Add(_r);
            }
        }

                        public string ObterCodigoDoBloco(Document doc, ObjectId entityId)
        {
            if (doc == null || entityId.IsNull) return null;

            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var br = tr.GetObject(entityId, OpenMode.ForRead) as BlockReference;
                if (br == null) return null;
                if (br.Layer != LayerM && br.Layer != LayerP && br.Layer != LayerV) return null;

                foreach (ObjectId attId in br.AttributeCollection)
                {
                    var att = tr.GetObject(attId, OpenMode.ForRead) as AttributeReference;
                    if (att != null && att.Tag == "CODIGO")
                    {
                        return att.TextString.Trim().ToUpperInvariant();
                    }
                }
            }

            return null;
        }

        public string AlterarTipoVerticeERenumerar(
            Document doc,
            WorkspaceState state,
            string codigoAlvo,
            string novoTipo)
        {
            var (mapa, novoCodigoAlvo) = _repo.AlterarTipoERenumerar(state.Credenciado, codigoAlvo, novoTipo);

            if (doc != null && mapa.Count > 0)
            {
                var db = doc.Database;
                using (doc.LockDocument())
                {
                    GarantirPadroesNoDesenho(db);

                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        var modelSpace = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                        foreach (ObjectId id in modelSpace)
                        {
                            var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                            if (br == null) continue;
                            if (br.Layer != LayerM && br.Layer != LayerP && br.Layer != LayerV) continue;

                            AttributeReference attCodigo = null;
                            AttributeReference attTipo = null;

                            foreach (ObjectId attId in br.AttributeCollection)
                            {
                                var att = tr.GetObject(attId, OpenMode.ForRead) as AttributeReference;
                                if (att == null) continue;
                                if (att.Tag == "CODIGO") attCodigo = att;
                                else if (att.Tag == "TIPO") attTipo = att;
                            }

                            if (attCodigo == null) continue;
                            if (!mapa.TryGetValue(attCodigo.TextString.Trim(), out var destino)) continue;

                            br.UpgradeOpen();
                            br.Layer = ObterNomeLayer(destino.NovoTipo);
                            br.BlockTableRecord = bt[ObterNomeBloco(destino.NovoTipo)];

                            attCodigo.UpgradeOpen();
                            attCodigo.TextString = destino.NovoCodigo;

                            if (attTipo != null)
                            {
                                attTipo.UpgradeOpen();
                                attTipo.TextString = destino.NovoTipo;
                            }
                        }

                        tr.Commit();
                    }
                }
            }

            SincronizarEstado(state);
            return novoCodigoAlvo;
        }


                public int ExcluirVerticesSelecionados(
            Document doc,
            WorkspaceState state,
            System.Collections.Generic.IEnumerable<string> codigosRemover)
        {
            var removerSet = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (codigosRemover != null)
            {
                foreach (var c in codigosRemover)
                {
                    if (!string.IsNullOrWhiteSpace(c))
                        removerSet.Add(c.Trim().ToUpperInvariant());
                }
            }
            if (removerSet.Count == 0) return 0;

            var (removidos, mapa) = _repo.ExcluirVerticesERenumerar(state.Credenciado, removerSet);
            if (doc != null)
            {
                var db = doc.Database;
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var modelSpace = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    foreach (ObjectId id in modelSpace)
                    {
                        var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                        if (br == null) continue;
                        if (br.Layer != LayerM && br.Layer != LayerP && br.Layer != LayerV) continue;

                        AttributeReference attCodigo = null;
                        foreach (ObjectId attId in br.AttributeCollection)
                        {
                            var att = tr.GetObject(attId, OpenMode.ForRead) as AttributeReference;
                            if (att != null && att.Tag == "CODIGO") { attCodigo = att; break; }
                        }
                        if (attCodigo == null) continue;

                        var codAtual = attCodigo.TextString.Trim().ToUpperInvariant();
                        if (removerSet.Contains(codAtual))
                        {
                            br.UpgradeOpen();
                            br.Erase(true);
                            continue;
                        }
                        if (mapa.TryGetValue(codAtual, out var destino))
                        {
                            attCodigo.UpgradeOpen();
                            attCodigo.TextString = destino.NovoCodigo;
                        }
                    }
                    tr.Commit();
                }
            }
            SincronizarEstado(state);
            return removidos;
        }

        public int RemoverVerticesDoDesenho(Document doc)
        {
            var db = doc.Database;
            int removidos = 0;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var modelSpace = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                foreach (ObjectId id in modelSpace)
                {
                    var ent = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (ent == null) continue;

                    if (ent.Layer == LayerM || ent.Layer == LayerP || ent.Layer == LayerV)
                    {
                        ent.UpgradeOpen();
                        ent.Erase(true);
                        removidos++;
                    }
                }

                tr.Commit();
            }

            return removidos;
        }

        public void ZerarCredenciado(WorkspaceState state)
        {
            _repo.ZerarCredenciado(state.Credenciado);
            SincronizarEstado(state);
        }


                private static string FormatarDecimalTabela(string valor, int casas)
        {
            if (double.TryParse(valor, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var num))
                return num.ToString("F" + casas, System.Globalization.CultureInfo.InvariantCulture);
            return valor;
        }

        private static void GarantirLayer(Database db, Transaction tr, string nome, Color cor)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(nome)) return;

            lt.UpgradeOpen();
            var ltr = new LayerTableRecord
            {
                Name = nome,
                Color = cor
            };
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }

        private static void GarantirBlocoVertice(Database db, Transaction tr, string nomeBloco, string layer, Color cor)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(nomeBloco)) return;

            bt.UpgradeOpen();
            var btr = new BlockTableRecord
            {
                Name = nomeBloco,
                Origin = Point3d.Origin
            };
            bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            var simbolo = new Circle(Point3d.Origin, Vector3d.ZAxis, 0.8)
            {
                Layer = layer,
                Color = cor
            };
            btr.AppendEntity(simbolo);
            tr.AddNewlyCreatedDBObject(simbolo, true);

            var attCodigo = new AttributeDefinition(
                new Point3d(1.2, 0.6, 0.0),
                string.Empty,
                "CODIGO",
                "Código SIGEF do vértice:",
                db.Textstyle)
            {
                Height = 1.2,
                Layer = layer,
                Color = cor
            };
            btr.AppendEntity(attCodigo);
            tr.AddNewlyCreatedDBObject(attCodigo, true);

            var attTipo = new AttributeDefinition(
                new Point3d(1.2, -1.0, 0.0),
                string.Empty,
                "TIPO",
                "Tipo (M, P ou V):",
                db.Textstyle)
            {
                Height = 0.9,
                Layer = layer,
                Color = cor,
                Invisible = true
            };
            btr.AppendEntity(attTipo);
            tr.AddNewlyCreatedDBObject(attTipo, true);
        }

        private static string ObterNomeLayer(string tipo) =>
            tipo == "M" ? LayerM : (tipo == "P" ? LayerP : LayerV);

        private static string ObterNomeBloco(string tipo) =>
                    tipo == "M" ? BlockM : (tipo == "P" ? BlockP : BlockV);

                public int InserirLote(
            Document doc,
            WorkspaceState state,
            System.Collections.Generic.IEnumerable<GeoWork.Core.Importers.ImportedPoint> pontos)
        {
            if (pontos == null) return 0;

            var db = doc.Database;
            int total = 0;

            using (doc.LockDocument())
            {
                GarantirPadroesNoDesenho(db);

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var modelSpace = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    var inseridosIds = new ObjectIdCollection();

                    foreach (var pt in pontos)
                    {
                        var t = (pt.Tipo == "M" || pt.Tipo == "P" || pt.Tipo == "V") ? pt.Tipo : "M";
                        var codigo = _repo.ReservarProximoCodigo(state.Credenciado, t);
                        var match = CodigoRegex.Match(codigo);
                        var numero = match.Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 1;

                        var row = new VertexRow
                        {
                            Codigo = codigo,
                            Tipo = t,
                            Este = pt.Este.ToString("F4", CultureInfo.InvariantCulture),
                            Norte = pt.Norte.ToString("F4", CultureInfo.InvariantCulture),
                            Altitude = pt.Altitude.ToString("F4", CultureInfo.InvariantCulture),
                            Confrontante = pt.Confrontante ?? string.Empty
                        };

                        var btr = (BlockTableRecord)tr.GetObject(bt[ObterNomeBloco(t)], OpenMode.ForRead);
                        var br = new BlockReference(new Point3d(pt.Este, pt.Norte, pt.Altitude), btr.ObjectId)
                        {
                            Layer = ObterNomeLayer(t)
                        };

                        modelSpace.AppendEntity(br);
                        tr.AddNewlyCreatedDBObject(br, true);
                        inseridosIds.Add(br.ObjectId);

                        foreach (ObjectId id in btr)
                        {
                            var ent = tr.GetObject(id, OpenMode.ForRead);
                            if (ent is AttributeDefinition attDef && !attDef.Constant)
                            {
                                var attRef = new AttributeReference();
                                attRef.SetAttributeFromBlock(attDef, br.BlockTransform);
                                attRef.TextString = attDef.Tag == "CODIGO" ? codigo : t;
                                br.AttributeCollection.AppendAttribute(attRef);
                                tr.AddNewlyCreatedDBObject(attRef, true);
                            }
                        }

                        _repo.SalvarOuAtualizarVertice(state.Credenciado, row, numero, state.FusoSelecionado);
                        total++;
                    }

                    if (inseridosIds.Count > 0)
                    {
                        var drawOrder = (DrawOrderTable)tr.GetObject(modelSpace.DrawOrderTableId, OpenMode.ForWrite);
                        drawOrder.MoveToTop(inseridosIds);
                    }

                    tr.Commit();
                }
            }

            SincronizarEstado(state);
            return total;
        }
            
    }

    
}

