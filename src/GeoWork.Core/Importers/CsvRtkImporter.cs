using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GeoWork.Core.Importers
{
    public sealed class ImportedPoint
    {
        public string OrigemId { get; set; } = string.Empty;
        public string Tipo { get; set; } = "M";
        public double Este { get; set; }
        public double Norte { get; set; }
        public double Altitude { get; set; }
        public string Confrontante { get; set; } = string.Empty;
    }

    public sealed class CsvImportResult
    {
        public List<ImportedPoint> Pontos { get; } = new List<ImportedPoint>();
        public List<string> Avisos { get; } = new List<string>();
        public char SeparadorDetectado { get; set; }
    }

    public static class CsvRtkImporter
    {
        public static CsvImportResult LerArquivo(string filePath, string tipoPadrao = "M")
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("Arquivo CSV/TXT não encontrado.", filePath);
            }

            var tipoFallback = NormalizarTipo(tipoPadrao, "M");
            var linhas = File.ReadAllLines(filePath)
                .Select(l => l.Trim())
                .Where(l => !string.IsNullOrEmpty(l) && !l.StartsWith("#"))
                .ToList();

            var result = new CsvImportResult();
            if (linhas.Count == 0)
            {
                result.Avisos.Add("Arquivo vazio.");
                return result;
            }

            var sep = DetectarSeparador(linhas[0]);
            result.SeparadorDetectado = sep;

            for (int i = 0; i < linhas.Count; i++)
            {
                var cols = QuebrarLinha(linhas[i], sep);
                if (cols.Length < 2)
                {
                    result.Avisos.Add($"Linha {i + 1}: menos de 2 colunas.");
                    continue;
                }

                // Ignora linha de cabeçalho textual
                if (i == 0 && !cols.Any(c => TryParseDoubleFlex(c, out _)))
                {
                    continue;
                }

                if (!TryExtrairPonto(cols, tipoFallback, out var pt))
                {
                    result.Avisos.Add($"Linha {i + 1}: coordenadas inválidas.");
                    continue;
                }

                result.Pontos.Add(pt);
            }

            return result;
        }

        private static bool TryExtrairPonto(string[] cols, string tipoFallback, out ImportedPoint pt)
        {
            pt = null;

            // Caso 1: começa com número -> E, N [, Z [, TIPO [, CONFRONTANTE]]]
            if (TryParseDoubleFlex(cols[0], out var v0) && TryParseDoubleFlex(cols[1], out var v1))
            {
                var (e, n) = AjustarOrdemUtmSul(v0, v1);
                var z = cols.Length >= 3 && TryParseDoubleFlex(cols[2], out var vz) ? vz : 0.0;
                var tipo = cols.Length >= 4 ? NormalizarTipo(cols[3], tipoFallback) : tipoFallback;
                var conf = cols.Length >= 5 ? cols[4].Trim() : string.Empty;

                pt = new ImportedPoint
                {
                    Tipo = tipo,
                    Este = e,
                    Norte = n,
                    Altitude = z,
                    Confrontante = conf
                };
                return true;
            }

            // Caso 2: começa com ID/descrição -> ID, E, N [, Z [, TIPO [, CONFRONTANTE]]]
            if (cols.Length >= 3 && TryParseDoubleFlex(cols[1], out var c1) && TryParseDoubleFlex(cols[2], out var c2))
            {
                var (e, n) = AjustarOrdemUtmSul(c1, c2);
                var z = cols.Length >= 4 && TryParseDoubleFlex(cols[3], out var vz) ? vz : 0.0;
                var tipo = InferirTipo(cols, tipoFallback);
                var conf = cols.Length >= 6 ? cols[5].Trim() : string.Empty;

                pt = new ImportedPoint
                {
                    OrigemId = cols[0].Trim(),
                    Tipo = tipo,
                    Este = e,
                    Norte = n,
                    Altitude = z,
                    Confrontante = conf
                };
                return true;
            }

            return false;
        }

        private static (double Este, double Norte) AjustarOrdemUtmSul(double a, double b)
        {
            // Em UTM Hemisfério Sul, Norte fica na casa de 6.000.000–10.000.000 e Este entre 100.000–900.000
            if (a > 1_000_000.0 && b > 50_000.0 && b < 1_000_000.0)
            {
                return (b, a);
            }
            return (a, b);
        }

        private static string InferirTipo(string[] cols, string fallback)
        {
            if (cols.Length >= 5)
            {
                return NormalizarTipo(cols[4], fallback);
            }

            var id = cols[0].ToUpperInvariant();
            if (id.Contains("-P-") || id.StartsWith("P")) return "P";
            if (id.Contains("-V-") || id.StartsWith("V")) return "V";
            if (id.Contains("-M-") || id.StartsWith("M")) return "M";
            return fallback;
        }

        private static string NormalizarTipo(string valor, string fallback)
        {
            var t = (valor ?? string.Empty).Trim().ToUpperInvariant();
            if (t == "M" || t == "P" || t == "V") return t;
            return fallback;
        }

        private static char DetectarSeparador(string linha)
        {
            var candidatos = new[] { ';', '\t', ',' };
            char melhor = ';';
            int max = 0;

            foreach (var c in candidatos)
            {
                int count = linha.Count(ch => ch == c);
                if (count > max)
                {
                    max = count;
                    melhor = c;
                }
            }

            return max > 0 ? melhor : ' ';
        }

        private static string[] QuebrarLinha(string linha, char sep)
        {
            if (sep == ' ')
            {
                return linha.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            }
            return linha.Split(sep).Select(p => p.Trim().Trim('"')).ToArray();
        }

        private static bool TryParseDoubleFlex(string texto, out double valor)
        {
            valor = 0.0;
            if (string.IsNullOrWhiteSpace(texto)) return false;

            var s = texto.Trim();
            bool temVirgula = s.Contains(',');
            bool temPonto = s.Contains('.');

            if (temVirgula && temPonto)
            {
                // Formato brasileiro 1.234,56 vs americano 1,234.56
                if (s.LastIndexOf(',') > s.LastIndexOf('.'))
                {
                    s = s.Replace(".", string.Empty).Replace(',', '.');
                }
                else
                {
                    s = s.Replace(",", string.Empty);
                }
            }
            else if (temVirgula)
            {
                s = s.Replace(',', '.');
            }

            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out valor);
        }
    }
}
