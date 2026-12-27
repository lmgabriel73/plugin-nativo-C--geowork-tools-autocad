# GeoWork Tools for AutoCAD

Plugin nativo compilado em C# (.NET Framework 4.8) para AutoCAD, com interface lateral acoplável em WPF (`PaletteSet`) e persistência local em SQLite (`System.Data.SQLite`).

## Arquitetura

- `GeoWork.Core`: modelos (`WorkspaceState`, `VertexRow`, `CredenciadoResumo`) e repositório SQLite (`ControleVerticesRepository`).
- `GeoWork.UI`: painel WPF acoplável (`GeoWorkPaletteControl`), stepper de etapas, badges de contadores (`M`, `P`, `V`) e tabela interativa (`DataGrid`).
- `GeoWork.Cad`: comandos AutoCAD (`GeoWorkApp`), manipulação de blocos/layers (`VertexCadService`) e fechamento de perímetro/offset (`PerimeterCadService`).
- Pacote implantado em `C:\ProgramData\Autodesk\ApplicationPlugins\GeoWorkTools.bundle`.

## Histórico de implementação

### Etapa 1 — Vértices e Credenciados SIGEF
- Controle de sequências independentes por credenciado e tipo (`M`, `P` e `V`) no SQLite.
- Listagem automática de outros credenciados SIGEF abaixo do credenciado ativo, exibindo seus contadores `M`, `P` e `V` e permitindo alternar com um clique.
- Edição de tipo de vértice (`GWEDITAR`) com seleção pela tabela ou clique direto no bloco no mapa, renumerando automaticamente as sequências sem deixar lacunas e atualizando bloco, layer e atributos.
- Exclusão única e múltipla de vértices (`GWDELETAR`) pela tabela (`SelectionMode="Extended"`, com `Ctrl`/`Shift`) ou por clique/janela arrastada no mapa, sincronizando desenho, banco e contadores.
- Zoom direto no vértice com duplo clique na linha da tabela (`FocarVertice`).

### Etapa 2 — Vetorização e Limites
- Fechamento de perímetro (`GWPERIMETRO`) com seleção dos vértices de um polígono específico no mapa, na tabela ou usando todos os vértices do credenciado.
- Ordenação automática iniciando no vértice mais ao norte (maior `N`, desempatando pelo menor `E`) e seguindo em sentido horário, atribuindo a menor numeração ao vértice inicial e sequência crescente aos demais.
- Cálculo de azimute (`GG°MM'SS"`), distância (`m`), área (`m²` e `ha`) e perímetro total, gravando na polilinha do layer `GW_PERIMETRO` e na tabela.
- Geração de faixa/offset (`GWOFFSET`) a partir de polilinha existente ou de vértices selecionados (caixa de seleção), criando a linha no layer `GW_FAIXA_OFFSET` acima da ortofoto e inserindo os vértices virtuais `V`.
- Exclusão de perímetro (`GWDELPERIMETRO`) e exclusão de offset (`GWDELOFFSET`) clicando na linha ou em qualquer vértice `V` vinculado, removendo ambos e renumerando o restante.

### Padronização da tabela
- Colunas `Tipo`, `Coord Ex (m)` (4 casas decimais), `Coord Ny (m)` (4 casas decimais), `Cota(z)` (3 casas decimais), `Az` e `Dist`.
- Ordenação crescente por `tipo` e `numero`.

## Próximos passos
- Etapa 3: Auditoria topológica (fechamento, duplicados, colineares, órfãos e zoom direto no erro).
## Compilação e implantação

1. Feche o AutoCAD (`acad.exe`), pois as DLLs em .NET Framework 4.8 ficam travadas em memória enquanto a sessão estiver aberta.
2. Compile a solução e copie o pacote gerado para a pasta de plugins do AutoCAD:

```powershell
\$root = "C:\GeoWork Tools for Autocad"
dotnet build (Join-Path \$root "GeoWorkTools.sln") -c Debug -p:Platform=x64
Copy-Item (Join-Path \$root "deploy\GeoWorkTools.bundle") "C:\ProgramData\Autodesk\ApplicationPlugins\" -Recurse -Force
```

3. Reabra o AutoCAD para carregar automaticamente o `GeoWorkTools.bundle`.