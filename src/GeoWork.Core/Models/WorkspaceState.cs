using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GeoWork.Core.Models
{
        public sealed class CredenciadoResumo
    {
        public string Credenciado { get; set; } = string.Empty;
        public int ContadorM { get; set; }
        public int ContadorP { get; set; }
        public int ContadorV { get; set; }
    }

    public sealed class VertexRow
    {
        public string Codigo { get; set; } = string.Empty;
        public string Tipo { get; set; } = "M";
        public string Este { get; set; } = string.Empty;
        public string Norte { get; set; } = string.Empty;
        public string Altitude { get; set; } = string.Empty;
        public string Azimute { get; set; } = string.Empty;
        public string Distancia { get; set; } = string.Empty;
        public string Confrontante { get; set; } = string.Empty;
    }

    public sealed class WorkspaceState : INotifyPropertyChanged
    {
        private string _credenciado = "ABCD";
        private int _contadorM;
        private int _contadorP;
        private int _contadorV;
        private string _fusoSelecionado = "SIRGAS 2000 / UTM 22S (EPSG:31982)";
        private string _saudeDesenho = "OK";
        private int _etapaAtiva = 1;

        public string Credenciado
        {
            get => _credenciado;
            set
            {
                var clean = (value ?? string.Empty).Trim().ToUpperInvariant();
                if (clean.Length > 4) clean = clean.Substring(0, 4);
                if (_credenciado != clean) { _credenciado = clean; OnPropertyChanged(); }
            }
        }

        public int ContadorM { get => _contadorM; set { _contadorM = value; OnPropertyChanged(); } }
        public int ContadorP { get => _contadorP; set { _contadorP = value; OnPropertyChanged(); } }
        public int ContadorV { get => _contadorV; set { _contadorV = value; OnPropertyChanged(); } }
        public string FusoSelecionado { get => _fusoSelecionado; set { _fusoSelecionado = value; OnPropertyChanged(); } }
        public string SaudeDesenho { get => _saudeDesenho; set { _saudeDesenho = value; OnPropertyChanged(); } }

        public int EtapaAtiva
        {
            get => _etapaAtiva;
            set
            {
                var clamped = Math.Max(1, Math.Min(6, value));
                if (_etapaAtiva != clamped) { _etapaAtiva = clamped; OnPropertyChanged(); }
            }
        }

        public ObservableCollection<string> FusosDisponiveis { get; } = new ObservableCollection<string>
        {
            "SIRGAS 2000 / UTM 21S (EPSG:31981)",
            "SIRGAS 2000 / UTM 22S (EPSG:31982)",
            "SIRGAS 2000 / UTM 23S (EPSG:31983)",
            "SIRGAS 2000 / UTM 24S (EPSG:31984)",
            "SIRGAS 2000 Geográfico (EPSG:4674)",
            "WGS 84 Geográfico (EPSG:4326)"
        };

        public ObservableCollection<VertexRow> Vertices { get; } = new ObservableCollection<VertexRow>();
        public ObservableCollection<CredenciadoResumo> OutrosCredenciados { get; } = new ObservableCollection<CredenciadoResumo>();

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}