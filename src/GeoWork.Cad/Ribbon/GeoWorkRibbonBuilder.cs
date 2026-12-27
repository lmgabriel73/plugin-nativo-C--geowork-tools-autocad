using System;
using System.Linq;
using System.Windows.Input;
using Autodesk.Windows;

namespace GeoWork.Cad.Ribbon
{
    internal sealed class RelayActionCommand : ICommand
    {
        private readonly Action _action;
        public RelayActionCommand(Action action) => _action = action;
        public event EventHandler CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object parameter) => true;
        public void Execute(object parameter) => _action?.Invoke();
    }

    public static class GeoWorkRibbonBuilder
    {
        private const string TabId = "GEOWORK_RIBBON_TAB";

        public static void EnsureRibbon(Action<int> openStage)
        {
            var ribbon = ComponentManager.Ribbon;
            if (ribbon == null) return;

            var existing = ribbon.Tabs.FirstOrDefault(t => t.Id == TabId);
            if (existing != null) { existing.IsActive = true; return; }

            var tab = new RibbonTab { Id = TabId, Title = "GeoWork", IsVisible = true };
            var stages = new[]
            {
                (1, "1. Preparação", "Pontos M/P/V"),
                (2, "2. Vetorização", "Limites e Offset"),
                (3, "3. Auditoria", "Topologia"),
                (4, "4. Anotações", "Confrontantes"),
                (5, "5. Prancha ABNT", "A0–A4 e Tabelas"),
                (6, "6. Entrega", "SIGEF / DB")
            };

            foreach (var (step, panelTitle, buttonText) in stages)
            {
                var source = new RibbonPanelSource { Title = panelTitle };
                var capturedStep = step;
                source.Items.Add(new RibbonButton
                {
                    Text = buttonText,
                    ShowText = true,
                    Size = RibbonItemSize.Large,
                    CommandHandler = new RelayActionCommand(() => openStage(capturedStep))
                });
                tab.Panels.Add(new RibbonPanel { Source = source });
            }

            ribbon.Tabs.Add(tab);
            tab.IsActive = true;
        }
    }
}