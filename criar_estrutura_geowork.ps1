$ErrorActionPreference = "Stop"

$Root = "C:\GeoWork Tools for Autocad"
$AcadDir = "C:\Program Files\Autodesk\AutoCAD 2022"
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Write-Utf8File {
    param([string]$RelativePath, [string]$Content)
    $FullPath = Join-Path $Root $RelativePath
    $Dir = Split-Path -Parent $FullPath
    if (-not (Test-Path $Dir)) { New-Item -ItemType Directory -Path $Dir -Force | Out-Null }
    [System.IO.File]::WriteAllText($FullPath, $Content, $Utf8NoBom)
    Write-Host "Criado: $RelativePath" -ForegroundColor Cyan
}

@(
    "src\GeoWork.Core\Models", "src\GeoWork.Core\Database",
    "src\GeoWork.Core\Geodesy", "src\GeoWork.Core\Exporters",
    "src\GeoWork.UI\Themes", "src\GeoWork.UI\Views", "src\GeoWork.UI\ViewModels",
    "src\GeoWork.Cad\Ribbon", "src\GeoWork.Cad\Palettes", "src\GeoWork.Cad\Services",
    "dados", "deploy\GeoWorkTools.bundle\Contents\Win64"
) | ForEach-Object {
    $p = Join-Path $Root $_
    if (-not (Test-Path $p)) { New-Item -ItemType Directory -Path $p -Force | Out-Null }
}

Write-Utf8File "GeoWorkTools.sln" @'
Microsoft Visual Studio Solution File, Format Version 12.00
# Visual Studio Version 17
VisualStudioVersion = 17.0.31903.59
MinimumVisualStudioVersion = 10.0.40219.1
Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "src", "src", "{11111111-1111-1111-1111-111111111111}"
EndProject
Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "GeoWork.Core", "src\GeoWork.Core\GeoWork.Core.csproj", "{22222222-2222-2222-2222-222222222222}"
EndProject
Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "GeoWork.UI", "src\GeoWork.UI\GeoWork.UI.csproj", "{33333333-3333-3333-3333-333333333333}"
EndProject
Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "GeoWork.Cad", "src\GeoWork.Cad\GeoWork.Cad.csproj", "{44444444-4444-4444-4444-444444444444}"
EndProject
Global
	GlobalSection(SolutionConfigurationPlatforms) = preSolution
		Debug|x64 = Debug|x64
		Release|x64 = Release|x64
	EndGlobalSection
	GlobalSection(ProjectConfigurationPlatforms) = postSolution
		{22222222-2222-2222-2222-222222222222}.Debug|x64.ActiveCfg = Debug|x64
		{22222222-2222-2222-2222-222222222222}.Debug|x64.Build.0 = Debug|x64
		{22222222-2222-2222-2222-222222222222}.Release|x64.ActiveCfg = Release|x64
		{22222222-2222-2222-2222-222222222222}.Release|x64.Build.0 = Release|x64
		{33333333-3333-3333-3333-333333333333}.Debug|x64.ActiveCfg = Debug|x64
		{33333333-3333-3333-3333-333333333333}.Debug|x64.Build.0 = Debug|x64
		{33333333-3333-3333-3333-333333333333}.Release|x64.ActiveCfg = Release|x64
		{33333333-3333-3333-3333-333333333333}.Release|x64.Build.0 = Release|x64
		{44444444-4444-4444-4444-444444444444}.Debug|x64.ActiveCfg = Debug|x64
		{44444444-4444-4444-4444-444444444444}.Debug|x64.Build.0 = Debug|x64
		{44444444-4444-4444-4444-444444444444}.Release|x64.ActiveCfg = Release|x64
		{44444444-4444-4444-4444-444444444444}.Release|x64.Build.0 = Release|x64
	EndGlobalSection
	GlobalSection(NestedProjects) = preSolution
		{22222222-2222-2222-2222-222222222222} = {11111111-1111-1111-1111-111111111111}
		{33333333-3333-3333-3333-333333333333} = {11111111-1111-1111-1111-111111111111}
		{44444444-4444-4444-4444-444444444444} = {11111111-1111-1111-1111-111111111111}
	EndGlobalSection
EndGlobal
'@

Write-Utf8File "src\GeoWork.Core\GeoWork.Core.csproj" @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <Platforms>x64</Platforms>
    <PlatformTarget>x64</PlatformTarget>
    <LangVersion>10.0</LangVersion>
    <Nullable>disable</Nullable>
    <RootNamespace>GeoWork.Core</RootNamespace>
    <AssemblyName>GeoWork.Core</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="ProjNET" Version="2.0.0" />
    <PackageReference Include="System.Data.SQLite.Core" Version="1.0.118" />
  </ItemGroup>
</Project>
'@

Write-Utf8File "src\GeoWork.UI\GeoWork.UI.csproj" @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <Platforms>x64</Platforms>
    <PlatformTarget>x64</PlatformTarget>
    <UseWPF>true</UseWPF>
    <LangVersion>10.0</LangVersion>
    <Nullable>disable</Nullable>
    <RootNamespace>GeoWork.UI</RootNamespace>
    <AssemblyName>GeoWork.UI</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\GeoWork.Core\GeoWork.Core.csproj" />
  </ItemGroup>
</Project>
'@

Write-Utf8File "src\GeoWork.Cad\GeoWork.Cad.csproj" @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <Platforms>x64</Platforms>
    <PlatformTarget>x64</PlatformTarget>
    <UseWPF>true</UseWPF>
    <LangVersion>10.0</LangVersion>
    <Nullable>disable</Nullable>
    <RootNamespace>GeoWork.Cad</RootNamespace>
    <AssemblyName>GeoWork.Cad</AssemblyName>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <OutputPath>..\..\deploy\GeoWorkTools.bundle\Contents\Win64\</OutputPath>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\GeoWork.Core\GeoWork.Core.csproj" />
    <ProjectReference Include="..\GeoWork.UI\GeoWork.UI.csproj" />
  </ItemGroup>
  <ItemGroup>
    <Reference Include="accoremgd"><HintPath>$AcadDir\accoremgd.dll</HintPath><Private>False</Private></Reference>
    <Reference Include="acdbmgd"><HintPath>$AcadDir\acdbmgd.dll</HintPath><Private>False</Private></Reference>
    <Reference Include="acmgd"><HintPath>$AcadDir\acmgd.dll</HintPath><Private>False</Private></Reference>
    <Reference Include="AdWindows"><HintPath>$AcadDir\AdWindows.dll</HintPath><Private>False</Private></Reference>
  </ItemGroup>
</Project>
"@

Write-Utf8File "deploy\GeoWorkTools.bundle\PackageContents.xml" @'
<?xml version="1.0" encoding="utf-8"?>
<ApplicationPackage SchemaVersion="1.0" AutodeskProduct="AutoCAD" ProductType="Application"
  Name="GeoWork Tools for AutoCAD" AppVersion="1.0.0"
  Description="Suíte INCRA/SIGEF e ABNT NBR 13.133 para AutoCAD 2022" Author="GeoWork Tools"
  ProductCode="{8A4E2F10-6C3B-4D9A-9F52-1C7B3E402022}" UpgradeCode="{5B9C1D20-3E7A-4A11-8B44-9D2E6F502022}">
  <CompanyDetails Name="GeoWork Tools" />
  <Components Description="AutoCAD 2022 x64 (.NET Framework 4.8)">
    <RuntimeRequirements OS="Win64" Platform="AutoCAD" SeriesMin="R24.1" SeriesMax="R24.1" />
    <ComponentEntry AppName="GeoWork.Cad" Version="1.0.0"
      ModuleName="./Contents/Win64/GeoWork.Cad.dll"
      AppDescription="Ribbon GeoWork e PaletteSet INCRA/SIGEF" LoadOnAutoCADStartup="True">
      <Commands GroupName="GEOWORK_CMDS">
        <Command Local="GEOWORK" Global="GEOWORK" />
      </Commands>
    </ComponentEntry>
  </Components>
</ApplicationPackage>
'@
Write-Utf8File "src\GeoWork.Core\Models\WorkspaceState.cs" @'
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GeoWork.Core.Models
{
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

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
'@

Write-Utf8File "src\GeoWork.UI\Themes\GeoWorkDarkTheme.xaml" @'
<ResourceDictionary xmlns="http://microsoft.com"
                    xmlns:x="http://microsoft.com">
  <SolidColorBrush x:Key="GwBgBrush" Color="#1E242B" />
  <SolidColorBrush x:Key="GwCardBrush" Color="#262E37" />
  <SolidColorBrush x:Key="GwBorderBrush" Color="#36414E" />
  <SolidColorBrush x:Key="GwTextBrush" Color="#E6EDF3" />
  <SolidColorBrush x:Key="GwLabelBrush" Color="#9FB0C3" />
  <SolidColorBrush x:Key="GwTypeMBrush" Color="#EF4444" />
  <SolidColorBrush x:Key="GwTypePBrush" Color="#38BDF8" />
  <SolidColorBrush x:Key="GwTypeVBrush" Color="#F59E0B" />
  <FontFamily x:Key="GwUiFont">Segoe UI</FontFamily>
  <FontFamily x:Key="GwMonoFont">Consolas, Cascadia Mono, Courier New</FontFamily>

  <Style x:Key="GwCardStyle" TargetType="Border">
    <Setter Property="Background" Value="{StaticResource GwCardBrush}" />
    <Setter Property="BorderBrush" Value="{StaticResource GwBorderBrush}" />
    <Setter Property="BorderThickness" Value="1" />
    <Setter Property="CornerRadius" Value="4" />
    <Setter Property="Padding" Value="8" />
  </Style>

  <Style x:Key="GwLabelStyle" TargetType="TextBlock">
    <Setter Property="Foreground" Value="{StaticResource GwLabelBrush}" />
    <Setter Property="FontFamily" Value="{StaticResource GwUiFont}" />
    <Setter Property="FontSize" Value="11" />
  </Style>

  <Style x:Key="GwStepButtonStyle" TargetType="Button">
    <Setter Property="Background" Value="{StaticResource GwCardBrush}" />
    <Setter Property="Foreground" Value="{StaticResource GwTextBrush}" />
    <Setter Property="BorderBrush" Value="{StaticResource GwBorderBrush}" />
    <Setter Property="BorderThickness" Value="1" />
    <Setter Property="FontFamily" Value="{StaticResource GwUiFont}" />
    <Setter Property="FontWeight" Value="SemiBold" />
    <Setter Property="Padding" Value="6,4" />
    <Setter Property="Margin" Value="0,0,4,0" />
    <Setter Property="Cursor" Value="Hand" />
  </Style>
</ResourceDictionary>
'@
Write-Utf8File "src\GeoWork.UI\Views\GeoWorkPaletteControl.xaml" @'
<UserControl x:Class="GeoWork.UI.Views.GeoWorkPaletteControl"
             xmlns="http://microsoft.com"
             xmlns:x="http://microsoft.com"
             Background="#1E242B" Foreground="#E6EDF3" FontFamily="Segoe UI">
  <UserControl.Resources>
    <ResourceDictionary>
      <ResourceDictionary.MergedDictionaries>
        <ResourceDictionary Source="/GeoWork.UI;component/Themes/GeoWorkDarkTheme.xaml" />
      </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
  </UserControl.Resources>
  <Grid Margin="8">
    <Grid.RowDefinitions>
      <RowDefinition Height="Auto" />
      <RowDefinition Height="Auto" />
      <RowDefinition Height="Auto" />
      <RowDefinition Height="*" />
    </Grid.RowDefinitions>

    <Border Grid.Row="0" Style="{StaticResource GwCardStyle}" Margin="0,0,0,8">
      <StackPanel>
        <Grid Margin="0,0,0,6">
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width="Auto" />
            <ColumnDefinition Width="72" />
            <ColumnDefinition Width="*" />
            <ColumnDefinition Width="Auto" />
          </Grid.ColumnDefinitions>
          <TextBlock Grid.Column="0" Text="SIGEF:" Style="{StaticResource GwLabelStyle}" VerticalAlignment="Center" Margin="0,0,6,0" />
          <TextBox Grid.Column="1" Text="{Binding Credenciado, UpdateSourceTrigger=PropertyChanged}"
                   MaxLength="4" CharacterCasing="Upper" Background="#1E242B" Foreground="#E6EDF3"
                   BorderBrush="#36414E" FontFamily="{StaticResource GwMonoFont}" FontWeight="Bold" Padding="4,2" />
          <StackPanel Grid.Column="2" Orientation="Horizontal" HorizontalAlignment="Center" VerticalAlignment="Center">
            <Border Background="#1E242B" BorderBrush="#EF4444" BorderThickness="1" CornerRadius="3" Padding="5,1" Margin="2,0">
              <TextBlock FontFamily="{StaticResource GwMonoFont}" FontSize="11" Foreground="#EF4444"><Run Text="M:" /><Run Text="{Binding ContadorM}" /></TextBlock>
            </Border>
            <Border Background="#1E242B" BorderBrush="#38BDF8" BorderThickness="1" CornerRadius="3" Padding="5,1" Margin="2,0">
              <TextBlock FontFamily="{StaticResource GwMonoFont}" FontSize="11" Foreground="#38BDF8"><Run Text="P:" /><Run Text="{Binding ContadorP}" /></TextBlock>
            </Border>
            <Border Background="#1E242B" BorderBrush="#F59E0B" BorderThickness="1" CornerRadius="3" Padding="5,1" Margin="2,0">
              <TextBlock FontFamily="{StaticResource GwMonoFont}" FontSize="11" Foreground="#F59E0B"><Run Text="V:" /><Run Text="{Binding ContadorV}" /></TextBlock>
            </Border>
          </StackPanel>
          <Border Grid.Column="3" Background="#1E242B" BorderBrush="#36414E" BorderThickness="1" CornerRadius="3" Padding="6,2">
            <TextBlock Text="{Binding SaudeDesenho}" FontSize="11" FontWeight="SemiBold" Foreground="#38BDF8" />
          </Border>
        </Grid>
        <Grid>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width="Auto" />
            <ColumnDefinition Width="*" />
          </Grid.ColumnDefinitions>
          <TextBlock Grid.Column="0" Text="SRC:" Style="{StaticResource GwLabelStyle}" VerticalAlignment="Center" Margin="0,0,6,0" />
          <ComboBox Grid.Column="1" ItemsSource="{Binding FusosDisponiveis}" SelectedItem="{Binding FusoSelecionado}" FontSize="11" />
        </Grid>
      </StackPanel>
    </Border>

    <UniformGrid Grid.Row="1" Columns="6" Margin="0,0,0,8">
      <Button Content="1" Tag="1" Click="OnStepClick" Style="{StaticResource GwStepButtonStyle}" ToolTip="1. Preparação e Pontos" />
      <Button Content="2" Tag="2" Click="OnStepClick" Style="{StaticResource GwStepButtonStyle}" ToolTip="2. Vetorização e Limites" />
      <Button Content="3" Tag="3" Click="OnStepClick" Style="{StaticResource GwStepButtonStyle}" ToolTip="3. Auditoria Topológica" />
      <Button Content="4" Tag="4" Click="OnStepClick" Style="{StaticResource GwStepButtonStyle}" ToolTip="4. Anotações e Confrontantes" />
      <Button Content="5" Tag="5" Click="OnStepClick" Style="{StaticResource GwStepButtonStyle}" ToolTip="5. Prancha ABNT e Tabelas" />
      <Button Content="6" Tag="6" Click="OnStepClick" Style="{StaticResource GwStepButtonStyle}" Margin="0" ToolTip="6. Entrega Digital e Controlador" />
    </UniformGrid>

    <Border Grid.Row="2" Style="{StaticResource GwCardStyle}" Margin="0,0,0,8">
      <StackPanel>
        <TextBlock x:Name="StageTitleText" Text="1. Preparação e Pontos" FontWeight="SemiBold" FontSize="12.5" Margin="0,0,0,4" />
        <TextBlock x:Name="StageDescText" Style="{StaticResource GwLabelStyle}" TextWrapping="Wrap" />
      </StackPanel>
    </Border>

    <DataGrid Grid.Row="3" ItemsSource="{Binding Vertices}" AutoGenerateColumns="False"
              Background="#262E37" Foreground="#E6EDF3" RowBackground="#1E242B" AlternatingRowBackground="#262E37"
              BorderBrush="#36414E" GridLinesVisibility="All" HorizontalGridLinesBrush="#36414E" VerticalGridLinesBrush="#36414E"
              FontFamily="{StaticResource GwMonoFont}" FontSize="11">
      <DataGrid.Columns>
        <DataGridTextColumn Header="Código" Binding="{Binding Codigo}" Width="90" />
        <DataGridTextColumn Header="T" Binding="{Binding Tipo}" Width="28" />
        <DataGridTextColumn Header="E (m)" Binding="{Binding Este}" Width="90" />
        <DataGridTextColumn Header="N (m)" Binding="{Binding Norte}" Width="95" />
        <DataGridTextColumn Header="Az" Binding="{Binding Azimute}" Width="75" />
        <DataGridTextColumn Header="Dist" Binding="{Binding Distancia}" Width="65" />
      </DataGrid.Columns>
    </DataGrid>
  </Grid>
</UserControl>
'@

Write-Utf8File "src\GeoWork.UI\Views\GeoWorkPaletteControl.xaml.cs" @'
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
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

        public WorkspaceState State { get; }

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
        }

        private void OnStepClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out var stage))
                SetStage(stage);
        }
    }
}
'@
Write-Utf8File "src\GeoWork.Cad\Ribbon\GeoWorkRibbonBuilder.cs" @'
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
'@

Write-Utf8File "src\GeoWork.Cad\GeoWorkApp.cs" @'
using System;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using GeoWork.Cad.Ribbon;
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

        public void Initialize() => GeoWorkRibbonBuilder.EnsureRibbon(OpenPaletteAtStage);

        public void Terminate()
        {
            if (_paletteSet != null) { _paletteSet.Dispose(); _paletteSet = null; }
        }

        [CommandMethod("GEOWORK")]
        public void ShowGeoWorkCommand()
        {
            GeoWorkRibbonBuilder.EnsureRibbon(OpenPaletteAtStage);
            OpenPaletteAtStage(State.EtapaAtiva);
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
                _paletteSet.AddVisual("Painel", _paletteControl);
            }

            _paletteControl.SetStage(stage);
            _paletteSet.Visible = true;
            _paletteSet.Dock = DockSides.Right;
        }
    }
}
'@

Write-Host "`nEstrutura criada com sucesso em: $Root" -ForegroundColor Green
