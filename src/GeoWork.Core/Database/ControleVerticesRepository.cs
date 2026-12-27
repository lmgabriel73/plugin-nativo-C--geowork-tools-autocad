using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using GeoWork.Core.Models;

namespace GeoWork.Core.Database
{
    public sealed class ControleVerticesRepository
    {
        private readonly string _dbPath;
        private readonly string _connectionString;

        public ControleVerticesRepository(string dbPath = null)
        {
            _dbPath = string.IsNullOrWhiteSpace(dbPath)
                ? Path.Combine(@"C:\GeoWork Tools for Autocad\dados", "controle_vertices.db")
                : dbPath;

            var dir = Path.GetDirectoryName(_dbPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            _connectionString = $"Data Source={_dbPath};Version=3;";
            EnsureSchema();
        }

        public string DatabasePath => _dbPath;

        private void EnsureSchema()
        {
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS controle_sequencia (
    credenciado TEXT NOT NULL,
    tipo        TEXT NOT NULL CHECK (tipo IN ('M', 'P', 'V')),
    ultimo_num  INTEGER NOT NULL DEFAULT 0,
    atualizado  TEXT NOT NULL,
    PRIMARY KEY (credenciado, tipo)
);

CREATE TABLE IF NOT EXISTS vertices (
    id           INTEGER PRIMARY KEY AUTOINCREMENT,
    credenciado  TEXT NOT NULL,
    codigo       TEXT NOT NULL UNIQUE,
    tipo         TEXT NOT NULL CHECK (tipo IN ('M', 'P', 'V')),
    numero       INTEGER NOT NULL,
    este         TEXT NOT NULL,
    norte        TEXT NOT NULL,
    altitude     TEXT NOT NULL DEFAULT '',
    azimute      TEXT NOT NULL DEFAULT '',
    distancia    TEXT NOT NULL DEFAULT '',
    confrontante TEXT NOT NULL DEFAULT '',
    fuso_src     TEXT NOT NULL DEFAULT '',
    criado_em    TEXT NOT NULL
);";
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public (int M, int P, int V) ObterContadores(string credenciado)
        {
            var cred = NormalizarCredenciado(credenciado);
            int m = 0, p = 0, v = 0;

            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
SELECT tipo, ultimo_num
FROM controle_sequencia
WHERE credenciado = @cred;";
                    cmd.Parameters.AddWithValue("@cred", cred);

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var tipo = reader.GetString(0);
                            var num = reader.GetInt32(1);
                            if (tipo == "M") m = num;
                            else if (tipo == "P") p = num;
                            else if (tipo == "V") v = num;
                        }
                    }
                }
            }

            return (m, p, v);
        }

        public string ReservarProximoCodigo(string credenciado, string tipo)
        {
            var cred = NormalizarCredenciado(credenciado);
            var t = NormalizarTipo(tipo);
            var agora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = @"
INSERT INTO controle_sequencia (credenciado, tipo, ultimo_num, atualizado)
VALUES (@cred, @tipo, 1, @agora)
ON CONFLICT(credenciado, tipo)
DO UPDATE SET ultimo_num = ultimo_num + 1, atualizado = @agora;

SELECT ultimo_num
FROM controle_sequencia
WHERE credenciado = @cred AND tipo = @tipo;";
                    cmd.Parameters.AddWithValue("@cred", cred);
                    cmd.Parameters.AddWithValue("@tipo", t);
                    cmd.Parameters.AddWithValue("@agora", agora);

                    var nextNum = Convert.ToInt32(cmd.ExecuteScalar());
                    tx.Commit();
                    return $"{cred}-{t}-{nextNum:D4}";
                }
            }
        }

        public void SalvarOuAtualizarVertice(string credenciado, VertexRow row, int numero, string fusoSrc)
        {
            if (row == null || string.IsNullOrWhiteSpace(row.Codigo))
            {
                throw new ArgumentException("Código do vértice é obrigatório.", nameof(row));
            }

            var cred = NormalizarCredenciado(credenciado);
            var t = NormalizarTipo(row.Tipo);
            var agora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = @"
INSERT INTO vertices (credenciado, codigo, tipo, numero, este, norte, altitude, azimute, distancia, confrontante, fuso_src, criado_em)
VALUES (@cred, @codigo, @tipo, @numero, @este, @norte, @alt, @az, @dist, @conf, @fuso, @agora)
ON CONFLICT(codigo) DO UPDATE SET
    este = excluded.este,
    norte = excluded.norte,
    altitude = excluded.altitude,
    azimute = excluded.azimute,
    distancia = excluded.distancia,
    confrontante = excluded.confrontante,
    fuso_src = excluded.fuso_src;

INSERT INTO controle_sequencia (credenciado, tipo, ultimo_num, atualizado)
VALUES (@cred, @tipo, @numero, @agora)
ON CONFLICT(credenciado, tipo)
DO UPDATE SET
    ultimo_num = CASE WHEN excluded.ultimo_num > ultimo_num THEN excluded.ultimo_num ELSE ultimo_num END,
    atualizado = @agora;";
                    cmd.Parameters.AddWithValue("@cred", cred);
                    cmd.Parameters.AddWithValue("@codigo", row.Codigo.Trim().ToUpperInvariant());
                    cmd.Parameters.AddWithValue("@tipo", t);
                    cmd.Parameters.AddWithValue("@numero", numero);
                    cmd.Parameters.AddWithValue("@este", row.Este ?? string.Empty);
                    cmd.Parameters.AddWithValue("@norte", row.Norte ?? string.Empty);
                    cmd.Parameters.AddWithValue("@alt", row.Altitude ?? string.Empty);
                    cmd.Parameters.AddWithValue("@az", row.Azimute ?? string.Empty);
                    cmd.Parameters.AddWithValue("@dist", row.Distancia ?? string.Empty);
                    cmd.Parameters.AddWithValue("@conf", row.Confrontante ?? string.Empty);
                    cmd.Parameters.AddWithValue("@fuso", fusoSrc ?? string.Empty);
                    cmd.Parameters.AddWithValue("@agora", agora);

                    cmd.ExecuteNonQuery();
                    tx.Commit();
                }
            }
        }

        public List<VertexRow> ListarPorCredenciado(string credenciado)
        {
            var cred = NormalizarCredenciado(credenciado);
            var lista = new List<VertexRow>();

            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
SELECT codigo, tipo, este, norte, altitude, azimute, distancia, confrontante
FROM vertices
WHERE credenciado = @cred ORDER BY tipo ASC, numero ASC;";
                    cmd.Parameters.AddWithValue("@cred", cred);

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            lista.Add(new VertexRow
                            {
                                Codigo = reader.GetString(0),
                                Tipo = reader.GetString(1),
                                Este = reader.GetString(2),
                                Norte = reader.GetString(3),
                                Altitude = reader.GetString(4),
                                Azimute = reader.GetString(5),
                                Distancia = reader.GetString(6),
                                Confrontante = reader.GetString(7)
                            });
                        }
                    }
                }
            }

            return lista;
        }

                public (Dictionary<string, (string NovoCodigo, string NovoTipo)> MapaAlteracoes, string NovoCodigoAlvo)
            AlterarTipoERenumerar(string credenciado, string codigoAlvo, string novoTipo)
        {
            var cred = NormalizarCredenciado(credenciado);
            var alvo = (codigoAlvo ?? string.Empty).Trim().ToUpperInvariant();
            var tipoDestino = NormalizarTipo(novoTipo);
            var mapa = new Dictionary<string, (string NovoCodigo, string NovoTipo)>(StringComparer.OrdinalIgnoreCase);

            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    var registros = new List<(long Id, string CodigoAntigo, string Tipo, int Numero)>();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = @"
SELECT id, codigo, tipo, numero
FROM vertices
WHERE credenciado = @cred ORDER BY tipo ASC, numero ASC;";
                        cmd.Parameters.AddWithValue("@cred", cred);

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                registros.Add((
                                    reader.GetInt64(0),
                                    reader.GetString(1),
                                    reader.GetString(2),
                                    reader.GetInt32(3)));
                            }
                        }
                    }

                    int idxAlvo = registros.FindIndex(r =>
                        string.Equals(r.CodigoAntigo, alvo, StringComparison.OrdinalIgnoreCase));
                    if (idxAlvo < 0)
                    {
                        throw new InvalidOperationException($"Vértice '{alvo}' não encontrado para o credenciado '{cred}'.");
                    }

                    // Mantém a ordem de criação/inserção de cada sequência (M, P e V)
                    var ordenados = new List<(long Id, string CodigoAntigo, string NovoTipo)>();
                    for (int i = 0; i < registros.Count; i++)
                    {
                        var r = registros[i];
                        var t = i == idxAlvo ? tipoDestino : r.Tipo;
                        ordenados.Add((r.Id, r.CodigoAntigo, t));
                    }

                    var contadores = new Dictionary<string, int> { ["M"] = 0, ["P"] = 0, ["V"] = 0 };
                    var atualizacoes = new List<(long Id, string CodigoAntigo, string NovoCodigo, string NovoTipo, int NovoNumero)>();
                    string novoCodigoAlvo = alvo;

                    foreach (var item in ordenados)
                    {
                        contadores[item.NovoTipo]++;
                        int seq = contadores[item.NovoTipo];
                        string novoCodigo = $"{cred}-{item.NovoTipo}-{seq:D4}";

                        atualizacoes.Add((item.Id, item.CodigoAntigo, novoCodigo, item.NovoTipo, seq));
                        if (!string.Equals(item.CodigoAntigo, novoCodigo, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(item.CodigoAntigo, alvo, StringComparison.OrdinalIgnoreCase))
                        {
                            mapa[item.CodigoAntigo] = (novoCodigo, item.NovoTipo);
                        }

                        if (string.Equals(item.CodigoAntigo, alvo, StringComparison.OrdinalIgnoreCase))
                        {
                            novoCodigoAlvo = novoCodigo;
                        }
                    }

                    // Passo 1: códigos temporários para não violar UNIQUE(codigo) durante o deslocamento
                    using (var cmdTmp = conn.CreateCommand())
                    {
                        cmdTmp.Transaction = tx;
                        cmdTmp.CommandText = "UPDATE vertices SET codigo = @tmp WHERE id = @id;";
                        var pTmp = cmdTmp.Parameters.Add("@tmp", System.Data.DbType.String);
                        var pId = cmdTmp.Parameters.Add("@id", System.Data.DbType.Int64);

                        foreach (var u in atualizacoes)
                        {
                            pTmp.Value = $"__TMP__{u.Id}";
                            pId.Value = u.Id;
                            cmdTmp.ExecuteNonQuery();
                        }
                    }

                    // Passo 2: grava códigos, tipos e números definitivos
                    using (var cmdUpd = conn.CreateCommand())
                    {
                        cmdUpd.Transaction = tx;
                        cmdUpd.CommandText = @"
UPDATE vertices
SET codigo = @codigo, tipo = @tipo, numero = @numero
WHERE id = @id;";
                        var pCod = cmdUpd.Parameters.Add("@codigo", System.Data.DbType.String);
                        var pTipo = cmdUpd.Parameters.Add("@tipo", System.Data.DbType.String);
                        var pNum = cmdUpd.Parameters.Add("@numero", System.Data.DbType.Int32);
                        var pId = cmdUpd.Parameters.Add("@id", System.Data.DbType.Int64);

                        foreach (var u in atualizacoes)
                        {
                            pCod.Value = u.NovoCodigo;
                            pTipo.Value = u.NovoTipo;
                            pNum.Value = u.NovoNumero;
                            pId.Value = u.Id;
                            cmdUpd.ExecuteNonQuery();
                        }
                    }

                    // Passo 3: sincroniza controle_sequencia para M, P e V
                    var agora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    using (var cmdSeq = conn.CreateCommand())
                    {
                        cmdSeq.Transaction = tx;
                        cmdSeq.CommandText = @"
INSERT INTO controle_sequencia (credenciado, tipo, ultimo_num, atualizado)
VALUES (@cred, @tipo, @num, @agora)
ON CONFLICT(credenciado, tipo)
DO UPDATE SET ultimo_num = excluded.ultimo_num, atualizado = excluded.atualizado;";
                        var pCred = cmdSeq.Parameters.Add("@cred", System.Data.DbType.String);
                        var pTipo = cmdSeq.Parameters.Add("@tipo", System.Data.DbType.String);
                        var pNum = cmdSeq.Parameters.Add("@num", System.Data.DbType.Int32);
                        var pAgora = cmdSeq.Parameters.Add("@agora", System.Data.DbType.String);

                        foreach (var kv in contadores)
                        {
                            pCred.Value = cred;
                            pTipo.Value = kv.Key;
                            pNum.Value = kv.Value;
                            pAgora.Value = agora;
                            cmdSeq.ExecuteNonQuery();
                        }
                    }

                    tx.Commit();
                    return (mapa, novoCodigoAlvo);
                }
            }
        }


                public (int Removidos, Dictionary<string, (string NovoCodigo, string NovoTipo)> MapaAlteracoes)
            ExcluirVerticesERenumerar(string credenciado, IEnumerable<string> codigosRemover)
        {
            var cred = NormalizarCredenciado(credenciado);
            var removerSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (codigosRemover != null)
            {
                foreach (var c in codigosRemover)
                {
                    if (!string.IsNullOrWhiteSpace(c))
                        removerSet.Add(c.Trim().ToUpperInvariant());
                }
            }

            var mapa = new Dictionary<string, (string NovoCodigo, string NovoTipo)>(StringComparer.OrdinalIgnoreCase);
            if (removerSet.Count == 0) return (0, mapa);

            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    var registros = new List<(long Id, string CodigoAntigo, string Tipo)>();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = "SELECT id, codigo, tipo FROM vertices WHERE credenciado = @cred ORDER BY tipo ASC, numero ASC;";
                        cmd.Parameters.AddWithValue("@cred", cred);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                                registros.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
                        }
                    }

                    var idsRemover = new List<long>();
                    var restantes = new List<(long Id, string CodigoAntigo, string Tipo)>();
                    foreach (var r in registros)
                    {
                        if (removerSet.Contains(r.CodigoAntigo)) idsRemover.Add(r.Id);
                        else restantes.Add(r);
                    }

                    if (idsRemover.Count == 0) return (0, mapa);

                    using (var cmdDel = conn.CreateCommand())
                    {
                        cmdDel.Transaction = tx;
                        cmdDel.CommandText = "DELETE FROM vertices WHERE id = @id;";
                        var pDel = cmdDel.Parameters.Add("@id", System.Data.DbType.Int64);
                        foreach (var id in idsRemover) { pDel.Value = id; cmdDel.ExecuteNonQuery(); }
                    }

                    var contadores = new Dictionary<string, int> { ["M"] = 0, ["P"] = 0, ["V"] = 0 };
                    var atualizacoes = new List<(long Id, string CodigoAntigo, string NovoCodigo, string Tipo, int NovoNumero)>();
                    foreach (var item in restantes)
                    {
                        contadores[item.Tipo]++;
                        int seq = contadores[item.Tipo];
                        string novoCodigo = $"{cred}-{item.Tipo}-{seq:D4}";
                        atualizacoes.Add((item.Id, item.CodigoAntigo, novoCodigo, item.Tipo, seq));
                        if (!string.Equals(item.CodigoAntigo, novoCodigo, StringComparison.OrdinalIgnoreCase))
                            mapa[item.CodigoAntigo] = (novoCodigo, item.Tipo);
                    }

                    using (var cmdTmp = conn.CreateCommand())
                    {
                        cmdTmp.Transaction = tx;
                        cmdTmp.CommandText = "UPDATE vertices SET codigo = @tmp WHERE id = @id;";
                        var pTmp = cmdTmp.Parameters.Add("@tmp", System.Data.DbType.String);
                        var pId = cmdTmp.Parameters.Add("@id", System.Data.DbType.Int64);
                        foreach (var u in atualizacoes) { pTmp.Value = $"__TMP__{u.Id}"; pId.Value = u.Id; cmdTmp.ExecuteNonQuery(); }
                    }

                    using (var cmdUpd = conn.CreateCommand())
                    {
                        cmdUpd.Transaction = tx;
                        cmdUpd.CommandText = "UPDATE vertices SET codigo = @codigo, numero = @numero WHERE id = @id;";
                        var pCod = cmdUpd.Parameters.Add("@codigo", System.Data.DbType.String);
                        var pNum = cmdUpd.Parameters.Add("@numero", System.Data.DbType.Int32);
                        var pId = cmdUpd.Parameters.Add("@id", System.Data.DbType.Int64);
                        foreach (var u in atualizacoes)
                        {
                            pCod.Value = u.NovoCodigo;
                            pNum.Value = u.NovoNumero;
                            pId.Value = u.Id;
                            cmdUpd.ExecuteNonQuery();
                        }
                    }

                    var agora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    using (var cmdSeq = conn.CreateCommand())
                    {
                        cmdSeq.Transaction = tx;
                        cmdSeq.CommandText = "DELETE FROM controle_sequencia WHERE credenciado = @cred;";
                        cmdSeq.Parameters.AddWithValue("@cred", cred);
                        cmdSeq.ExecuteNonQuery();

                        cmdSeq.CommandText = "INSERT INTO controle_sequencia (credenciado, tipo, ultimo_num, atualizado) VALUES (@cred, @tipo, @num, @agora);";
                        foreach (var kv in contadores)
                        {
                            if (kv.Value <= 0) continue;
                            cmdSeq.Parameters.Clear();
                            cmdSeq.Parameters.AddWithValue("@cred", cred);
                            cmdSeq.Parameters.AddWithValue("@tipo", kv.Key);
                            cmdSeq.Parameters.AddWithValue("@num", kv.Value);
                            cmdSeq.Parameters.AddWithValue("@agora", agora);
                            cmdSeq.ExecuteNonQuery();
                        }
                    }

                    tx.Commit();
                    return (idsRemover.Count, mapa);
                }
            }
        }

                public Dictionary<string, (string NovoCodigo, string NovoTipo)>
            ReordenarApartirDoNorte(string credenciado, IList<string> codigosCiclo)
        {
            var cred = NormalizarCredenciado(credenciado);
            var mapa = new Dictionary<string, (string NovoCodigo, string NovoTipo)>(StringComparer.OrdinalIgnoreCase);
            if (codigosCiclo == null || codigosCiclo.Count < 2) return mapa;

            var setCiclo = new HashSet<string>(codigosCiclo, StringComparer.OrdinalIgnoreCase);
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    var todos = new List<(long Id, string Codigo, string Tipo, double E, double N)>();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = "SELECT id, codigo, tipo, este, norte FROM vertices WHERE credenciado = @cred ORDER BY tipo ASC, numero ASC;";
                        cmd.Parameters.AddWithValue("@cred", cred);
                        using (var rd = cmd.ExecuteReader())
                        {
                            while (rd.Read())
                            {
                                double.TryParse(rd.GetValue(3)?.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var e);
                                double.TryParse(rd.GetValue(4)?.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n);
                                todos.Add((rd.GetInt64(0), rd.GetString(1), rd.GetString(2), e, n));
                            }
                        }
                    }

                    var ciclo = todos.FindAll(v => setCiclo.Contains(v.Codigo));
                    if (ciclo.Count < 2) return mapa;

                    int idxNorte = 0;
                    for (int i = 1; i < ciclo.Count; i++)
                    {
                        bool maisNorte = ciclo[i].N > ciclo[idxNorte].N + 1e-6;
                        bool empateNorteMaisOeste = Math.Abs(ciclo[i].N - ciclo[idxNorte].N) <= 1e-6 && ciclo[i].E < ciclo[idxNorte].E;
                        if (maisNorte || empateNorteMaisOeste) idxNorte = i;
                    }

                    var rotacionado = new List<(long Id, string Codigo, string Tipo, double E, double N)>();
                                        for (int i = 0; i < ciclo.Count; i++)
                        rotacionado.Add(ciclo[(idxNorte + i) % ciclo.Count]);

                    double somaAreaRepo = 0.0;
                    for (int i = 0; i < rotacionado.Count; i++)
                    {
                        var p1 = rotacionado[i];
                        var p2 = rotacionado[(i + 1) % rotacionado.Count];
                        somaAreaRepo += (p1.E * p2.N) - (p2.E * p1.N);
                    }
                    if (somaAreaRepo > 0.0 && rotacionado.Count > 2)
                        rotacionado.Reverse(1, rotacionado.Count - 1);

                    // Numera cada tipo usando os numeros ja ocupados pelo proprio ciclo, em ordem crescente
                    var numerosPorTipo = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var item in ciclo)
                    {
                        var partes = item.Codigo.Split('-');
                        int num = partes.Length == 3 && int.TryParse(partes[2], out var p) ? p : 1;
                        if (!numerosPorTipo.ContainsKey(item.Tipo)) numerosPorTipo[item.Tipo] = new List<int>();
                        numerosPorTipo[item.Tipo].Add(num);
                    }
                    foreach (var kv in numerosPorTipo) kv.Value.Sort();

                    var usadoPorTipo = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["M"] = 0, ["P"] = 0, ["V"] = 0 };
                    var updates = new List<(long Id, string Antigo, string Novo, string Tipo, int Num)>();

                    foreach (var item in rotacionado)
                    {
                        int pos = usadoPorTipo[item.Tipo]++;
                        int novoNum = numerosPorTipo[item.Tipo][pos];
                        string novoCod = $"{cred}-{item.Tipo}-{novoNum:D4}";
                        updates.Add((item.Id, item.Codigo, novoCod, item.Tipo, novoNum));
                        if (!string.Equals(item.Codigo, novoCod, StringComparison.OrdinalIgnoreCase))
                            mapa[item.Codigo] = (novoCod, item.Tipo);
                    }

                    using (var cmdTmp = conn.CreateCommand())
                    {
                        cmdTmp.Transaction = tx;
                        cmdTmp.CommandText = "UPDATE vertices SET codigo = @tmp WHERE id = @id;";
                        var pTmp = cmdTmp.Parameters.Add("@tmp", System.Data.DbType.String);
                        var pId = cmdTmp.Parameters.Add("@id", System.Data.DbType.Int64);
                        foreach (var u in updates) { pTmp.Value = $"__TMP__{u.Id}"; pId.Value = u.Id; cmdTmp.ExecuteNonQuery(); }
                    }

                    using (var cmdUpd = conn.CreateCommand())
                    {
                        cmdUpd.Transaction = tx;
                        cmdUpd.CommandText = "UPDATE vertices SET codigo = @cod, numero = @num WHERE id = @id;";
                        var pCod = cmdUpd.Parameters.Add("@cod", System.Data.DbType.String);
                        var pNum = cmdUpd.Parameters.Add("@num", System.Data.DbType.Int32);
                        var pId = cmdUpd.Parameters.Add("@id", System.Data.DbType.Int64);
                        foreach (var u in updates) { pCod.Value = u.Novo; pNum.Value = u.Num; pId.Value = u.Id; cmdUpd.ExecuteNonQuery(); }
                    }

                    tx.Commit();
                }
            }
            return mapa;
        }

        public void ZerarCredenciado(string credenciado)
        {
            var cred = NormalizarCredenciado(credenciado);

            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = @"
                        DELETE FROM vertices WHERE credenciado = @cred;
                        DELETE FROM controle_sequencia WHERE credenciado = @cred;";
                    cmd.Parameters.AddWithValue("@cred", cred);
                    cmd.ExecuteNonQuery();
                    tx.Commit();
                }
            }
        }


                public List<CredenciadoResumo> ListarOutrosCredenciados(string credenciadoAtivo)
        {
            var ativo = NormalizarCredenciado(credenciadoAtivo);
            var mapa = new Dictionary<string, CredenciadoResumo>(StringComparer.OrdinalIgnoreCase);

            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
SELECT credenciado, tipo, ultimo_num
FROM controle_sequencia
WHERE credenciado <> @ativo
ORDER BY credenciado ASC;";
                    cmd.Parameters.AddWithValue("@ativo", ativo);

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var cred = reader.GetString(0).Trim().ToUpperInvariant();
                            var tipo = reader.GetString(1).Trim().ToUpperInvariant();
                            var num = reader.GetInt32(2);

                            if (!mapa.TryGetValue(cred, out var item))
                            {
                                item = new CredenciadoResumo { Credenciado = cred };
                                mapa[cred] = item;
                            }

                            if (tipo == "M") item.ContadorM = num;
                            else if (tipo == "P") item.ContadorP = num;
                            else if (tipo == "V") item.ContadorV = num;
                        }
                    }
                }
            }

            return new List<CredenciadoResumo>(mapa.Values);
        }

        private static string NormalizarCredenciado(string credenciado)
        {
            var clean = (credenciado ?? "ABCD").Trim().ToUpperInvariant();
            if (clean.Length == 0) return "ABCD";
            return clean.Length > 4 ? clean.Substring(0, 4) : clean;
        }

        private static string NormalizarTipo(string tipo)
        {
            var t = (tipo ?? "M").Trim().ToUpperInvariant();
            if (t == "M" || t == "P" || t == "V") return t;
            throw new ArgumentException($"Tipo de vértice inválido: '{tipo}'. Use M, P ou V.", nameof(tipo));
        }
    }
}
