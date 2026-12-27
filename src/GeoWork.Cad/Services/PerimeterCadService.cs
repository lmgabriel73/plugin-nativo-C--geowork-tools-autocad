using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using GeoWork.Core.Database;
using GeoWork.Core.Models;

namespace GeoWork.Cad.Services
{
    public sealed class PerimeterCadService
    {
        public const string LayerPerimetro = "GW_PERIMETRO";
        public const string LayerOffset = "GW_FAIXA_OFFSET";

        private readonly ControleVerticesRepository _repo;
        private readonly VertexCadService _vertexService;

        public PerimeterCadService(ControleVerticesRepository repo, VertexCadService vertexService)
        {
            _repo = repo ?? throw new ArgumentNullException(nameof(repo));
            _vertexService = vertexService ?? throw new ArgumentNullException(nameof(vertexService));
        }

        public (int Vertices, double AreaM2, double PerimetroM) FecharPerimetroECalcular(
            Document doc,
            WorkspaceState state,
            IList<VertexRow> origem)
        {
            if (doc == null || origem == null || origem.Count < 3)
                throw new InvalidOperationException("Selecione ou carregue ao menos 3 vértices para fechar o perímetro.");

            var pts = new List<(VertexRow Row, double E, double N, double Z)>();
            foreach (var r in origem)
            {
                if (!double.TryParse(r.Este, NumberStyles.Float, CultureInfo.InvariantCulture, out var e) ||
                    !double.TryParse(r.Norte, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
                    continue;

                double.TryParse(r.Altitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var z);
                pts.Add((r, e, n, z));
            }

                        if (pts.Count < 3)
                throw new InvalidOperationException("Menos de 3 vértices com coordenadas válidas.");

            int idxNorte = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                bool maisNorte = pts[i].N > pts[idxNorte].N + 1e-6;
                bool empate = Math.Abs(pts[i].N - pts[idxNorte].N) <= 1e-6 && pts[i].E < pts[idxNorte].E;
                if (maisNorte || empate) idxNorte = i;
            }
            if (idxNorte > 0)
            {
                var rot = new List<(VertexRow Row, double E, double N, double Z)>(pts.Count);
                for (int i = 0; i < pts.Count; i++) rot.Add(pts[(idxNorte + i) % pts.Count]);
                pts = rot;
            }

                        double somaAreaCad = 0.0;
            for (int i = 0; i < pts.Count; i++)
            {
                var p1 = pts[i];
                var p2 = pts[(i + 1) % pts.Count];
                somaAreaCad += (p1.E * p2.N) - (p2.E * p1.N);
            }
            if (somaAreaCad > 0.0 && pts.Count > 2)
                pts.Reverse(1, pts.Count - 1);

            var codCiclo = new List<string>(pts.Count);
            foreach (var item in pts) codCiclo.Add(item.Row.Codigo);
            var mapaCod = _repo.ReordenarApartirDoNorte(state.Credenciado, codCiclo);
            foreach (var item in pts)
                if (mapaCod.TryGetValue(item.Row.Codigo, out var dest)) item.Row.Codigo = dest.NovoCodigo;

            double area = 0.0;
            double perimetro = 0.0;

            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                double dE = b.E - a.E;
                double dN = b.N - a.N;
                double dist = Math.Sqrt(dE * dE + dN * dN);
                double azRad = Math.Atan2(dE, dN);
                if (azRad < 0) azRad += 2.0 * Math.PI;

                a.Row.Azimute = FormatarDms(azRad * 180.0 / Math.PI);
                a.Row.Distancia = dist.ToString("F2", CultureInfo.InvariantCulture);

                int num = ExtrairNumero(a.Row.Codigo, i + 1);
                _repo.SalvarOuAtualizarVertice(state.Credenciado, a.Row, num, state.FusoSelecionado);

                area += (a.E * b.N) - (b.E * a.N);
                perimetro += dist;
            }

            area = Math.Abs(area) * 0.5;

            var db = doc.Database;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                GarantirLayer(db, tr, LayerPerimetro, Color.FromRgb(34, 197, 94));
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                var pl = new Polyline(pts.Count) { Layer = LayerPerimetro, Closed = true };
                for (int i = 0; i < pts.Count; i++)
                    pl.AddVertexAt(i, new Point2d(pts[i].E, pts[i].N), 0.0, 0.0, 0.0);

                                ms.AppendEntity(pl);
                tr.AddNewlyCreatedDBObject(pl, true);

                if (mapaCod.Count > 0)
                {
                    foreach (ObjectId id in ms)
                    {
                        if (tr.GetObject(id, OpenMode.ForRead) is BlockReference br &&
                            (br.Layer == VertexCadService.LayerM || br.Layer == VertexCadService.LayerP || br.Layer == VertexCadService.LayerV))
                        {
                            foreach (ObjectId attId in br.AttributeCollection)
                            {
                                if (tr.GetObject(attId, OpenMode.ForRead) is AttributeReference att && att.Tag == "CODIGO" &&
                                    mapaCod.TryGetValue(att.TextString.Trim(), out var dest))
                                {
                                    att.UpgradeOpen();
                                    att.TextString = dest.NovoCodigo;
                                }
                            }
                        }
                    }
                }
                tr.Commit();
            }

            _vertexService.SincronizarEstado(state);
            return (pts.Count, area, perimetro);
        }

                public int GerarOffsetComVerticesV(
            Document doc,
            WorkspaceState state,
            ObjectId polylineId,
            double distancia)
        {
            if (doc == null || polylineId.IsNull || Math.Abs(distancia) < 1e-4)
                throw new InvalidOperationException("Selecione uma polilinha e informe uma distância diferente de zero.");

            var novosPontos = new List<GeoWork.Core.Importers.ImportedPoint>();
            var db = doc.Database;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                GarantirLayer(db, tr, LayerOffset, Color.FromRgb(245, 158, 11));
                var pl = tr.GetObject(polylineId, OpenMode.ForRead) as Polyline;
                if (pl == null)
                    throw new InvalidOperationException("A entidade selecionada não é uma polilinha (LWPOLYLINE).");

                var curvas = pl.GetOffsetCurves(distancia);
                if (curvas == null || curvas.Count == 0)
                    throw new InvalidOperationException("Não foi possível gerar o offset para essa distância.");

                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                var topoIds = new ObjectIdCollection();

                foreach (DBObject obj in curvas)
                {
                    if (obj is Polyline offPl)
                    {
                        offPl.Layer = LayerOffset;
                        ms.AppendEntity(offPl);
                        tr.AddNewlyCreatedDBObject(offPl, true);
                        topoIds.Add(offPl.ObjectId);

                        for (int i = 0; i < offPl.NumberOfVertices; i++)
                        {
                            var p = offPl.GetPoint2dAt(i);
                            novosPontos.Add(new GeoWork.Core.Importers.ImportedPoint
                            {
                                Tipo = "V",
                                Este = p.X,
                                Norte = p.Y,
                                Altitude = 0.0
                            });
                        }
                    }
                    else
                    {
                        obj.Dispose();
                    }
                }

                if (topoIds.Count > 0)
                {
                    var drawOrder = (DrawOrderTable)tr.GetObject(ms.DrawOrderTableId, OpenMode.ForWrite);
                    drawOrder.MoveToTop(topoIds);
                }

                tr.Commit();
            }

            return novosPontos.Count > 0 ? _vertexService.InserirLote(doc, state, novosPontos) : 0;
        }

                public int GerarOffsetPorVerticesSelecionados(
            Document doc,
            WorkspaceState state,
            IList<VertexRow> vertices,
            double distancia,
            bool fechada = false)
        {
            if (doc == null || vertices == null || vertices.Count < 2)
                throw new InvalidOperationException("Selecione ao menos 2 vértices para criar a linha e o offset.");
            if (Math.Abs(distancia) < 1e-4)
                throw new InvalidOperationException("Informe uma distância diferente de zero.");

            var pts = new List<Point2d>();
            foreach (var r in vertices)
            {
                if (double.TryParse(r.Este, NumberStyles.Float, CultureInfo.InvariantCulture, out var e) &&
                    double.TryParse(r.Norte, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
                {
                    pts.Add(new Point2d(e, n));
                }
            }
            if (pts.Count < 2)
                throw new InvalidOperationException("Menos de 2 vértices com coordenadas válidas.");

            var novosPontos = new List<GeoWork.Core.Importers.ImportedPoint>();
            var db = doc.Database;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                GarantirLayer(db, tr, LayerOffset, Color.FromRgb(245, 158, 11));
                using (var basePl = new Polyline(pts.Count) { Closed = fechada && pts.Count >= 3 })
                {
                    for (int i = 0; i < pts.Count; i++)
                        basePl.AddVertexAt(i, pts[i], 0.0, 0.0, 0.0);

                    var curvas = basePl.GetOffsetCurves(distancia);
                    if (curvas == null || curvas.Count == 0)
                        throw new InvalidOperationException("Não foi possível gerar o offset para essa distância.");

                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    var topoIds = new ObjectIdCollection();

                    foreach (DBObject obj in curvas)
                    {
                        if (obj is Polyline offPl)
                        {
                            offPl.Layer = LayerOffset;
                            ms.AppendEntity(offPl);
                            tr.AddNewlyCreatedDBObject(offPl, true);
                            topoIds.Add(offPl.ObjectId);

                            for (int i = 0; i < offPl.NumberOfVertices; i++)
                            {
                                var p = offPl.GetPoint2dAt(i);
                                novosPontos.Add(new GeoWork.Core.Importers.ImportedPoint
                                {
                                    Tipo = "V",
                                    Este = p.X,
                                    Norte = p.Y,
                                    Altitude = 0.0
                                });
                            }
                        }
                        else
                        {
                            obj.Dispose();
                        }
                    }

                    if (topoIds.Count > 0)
                    {
                        var drawOrder = (DrawOrderTable)tr.GetObject(ms.DrawOrderTableId, OpenMode.ForWrite);
                        drawOrder.MoveToTop(topoIds);
                    }
                }
                tr.Commit();
            }

            return novosPontos.Count > 0 ? _vertexService.InserirLote(doc, state, novosPontos) : 0;
        }

                public bool DeletarPerimetro(Document doc, ObjectId entityId)
        {
            if (doc == null || entityId.IsNull) return false;
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var pl = tr.GetObject(entityId, OpenMode.ForRead) as Polyline;
                if (pl == null || pl.Layer != LayerPerimetro) return false;
                pl.UpgradeOpen();
                pl.Erase(true);
                tr.Commit();
                return true;
            }
        }

        public int DeletarOffsetEVinculados(Document doc, WorkspaceState state, ObjectId entityId)
        {
            if (doc == null || entityId.IsNull) return 0;
            var codigos = new List<string>();
            var db = doc.Database;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                var ent = tr.GetObject(entityId, OpenMode.ForRead);
                Polyline alvoPl = ent as Polyline;

                if (alvoPl != null && alvoPl.Layer != LayerOffset) return 0;

                if (alvoPl == null && ent is BlockReference brClicado)
                {
                    var p = new Point2d(brClicado.Position.X, brClicado.Position.Y);
                    foreach (ObjectId id in ms)
                    {
                        if (tr.GetObject(id, OpenMode.ForRead) is Polyline pl && pl.Layer == LayerOffset && PertenceAosCantos(pl, p, 0.05))
                        {
                            alvoPl = pl;
                            break;
                        }
                    }
                }

                if (alvoPl == null) return 0;

                var cantos = new List<Point2d>();
                for (int i = 0; i < alvoPl.NumberOfVertices; i++)
                    cantos.Add(alvoPl.GetPoint2dAt(i));

                foreach (ObjectId id in ms)
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is BlockReference br && br.Layer == VertexCadService.LayerV)
                    {
                        var pb = new Point2d(br.Position.X, br.Position.Y);
                        if (!cantos.Exists(c => c.GetDistanceTo(pb) <= 0.05)) continue;
                        foreach (ObjectId attId in br.AttributeCollection)
                        {
                            if (tr.GetObject(attId, OpenMode.ForRead) is AttributeReference att && att.Tag == "CODIGO")
                                codigos.Add(att.TextString.Trim().ToUpperInvariant());
                        }
                    }
                }

                alvoPl.UpgradeOpen();
                alvoPl.Erase(true);
                tr.Commit();
            }

            return codigos.Count > 0 ? _vertexService.ExcluirVerticesSelecionados(doc, state, codigos) : 0;
        }

        private static bool PertenceAosCantos(Polyline pl, Point2d pt, double tol)
        {
            for (int i = 0; i < pl.NumberOfVertices; i++)
                if (pl.GetPoint2dAt(i).GetDistanceTo(pt) <= tol) return true;
            return false;
        }

        private static string FormatarDms(double grausDec)
        {
            int g = (int)Math.Floor(grausDec);
            double minDec = (grausDec - g) * 60.0;
            int m = (int)Math.Floor(minDec);
            int s = (int)Math.Round((minDec - m) * 60.0);
            if (s >= 60) { s = 0; m++; }
            if (m >= 60) { m = 0; g = (g + 1) % 360; }
            return $"{g:D3}°{m:D2}'{s:D2}\"";
        }

        private static int ExtrairNumero(string codigo, int fallback)
        {
            if (string.IsNullOrWhiteSpace(codigo)) return fallback;
            var partes = codigo.Split('-');
            return partes.Length == 3 && int.TryParse(partes[2], out var n) ? n : fallback;
        }

        private static void GarantirLayer(Database db, Transaction tr, string nome, Color cor)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(nome)) return;
            lt.UpgradeOpen();
            var ltr = new LayerTableRecord { Name = nome, Color = cor };
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }
    }
}