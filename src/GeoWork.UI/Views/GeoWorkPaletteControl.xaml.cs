using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GeoWork.Core.Models;

namespace GeoWork.UI.Views
{
    public partial class GeoWorkPaletteControl : UserControl
    {
        private static readonly Dictionary<int, (string Title, string Desc)> StageInfo =
            new Dictionary<int, (string, string)>
            {
                [1] = ("1. Preparação e Pontos", "Layers/blocos M/P/V, CSV/TXT e nuvem RTK, inserção contínua, vizinhos e codificação."),
                [2] = ("2. Vetorização e Limites", "Perímetro, feições internas com rótulo duplo (m²/ha e m/km), desmembramento e offset."),
                [3] = ("3. Auditoria Topológica", "Fechamento, duplicados/colineares/órfãos, sobreposição/lacunas e zoom no erro."),
                [4] = ("4. Anotações e Confrontantes", "Rótulos, cotas por lado, símbolos, rosa dos ventos e ortofoto travada no fundo."),
                [5] = ("5. Prancha ABNT e Tabelas", "A0–A4 (25 mm / 10 mm), carimbo, viewport, malha UTM, convergência e quadros."),
                [6] = ("6. Entrega Digital e Controlador", "Planilha SIRGAS 2000, memorial, monografia, KMZ/KML, GeoJSON e controle_vertices.db.")
            };

        public event Action<VertexRow> VertexDoubleClicked;
        public event Action<string> ActionRequested;
        public event Action<string> CredenciadoSelected;

        public WorkspaceState State { get; }
        public VertexRow SelectedVertex => VerticesGrid?.SelectedItem as VertexRow;
        public List<VertexRow> SelectedVertices { get { var l = new List<VertexRow>(); if (VerticesGrid != null) { foreach (var i in VerticesGrid.SelectedItems) { if (i is VertexRow r) l.Add(r); } } return l; } }

        public GeoWorkPaletteControl(WorkspaceState state)
        {
            InitializeComponent();
            State = state;
            DataContext = State;
            SetStage(State.EtapaAtiva);
        }

        public void SetStage(int stage)
        {
            State.EtapaAtiva = stage;
            if (StageInfo.TryGetValue(State.EtapaAtiva, out var info))
            {
                StageTitleText.Text = info.Title;
                StageDescText.Text = info.Desc;
            }

                        bool isStage1 = State.EtapaAtiva == 1;
            bool isStage2 = State.EtapaAtiva == 2;
            Stage1ActionsGrid.Visibility = isStage1 ? Visibility.Visible : Visibility.Collapsed;
            Stage2ActionsGrid.Visibility = isStage2 ? Visibility.Visible : Visibility.Collapsed;
            StageDescText.Visibility = (!isStage1 && !isStage2) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnStepClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out var stage))
                SetStage(stage);
        }

        private void OnActionClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string cmd && !string.IsNullOrWhiteSpace(cmd))
                ActionRequested?.Invoke(cmd);
        }

                private void OnOutroCredenciadoClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string cred && !string.IsNullOrWhiteSpace(cred))
                CredenciadoSelected?.Invoke(cred);
        }

        private void OnVertexDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGrid grid && grid.SelectedItem is VertexRow row)
                VertexDoubleClicked?.Invoke(row);
        }
    }
}
