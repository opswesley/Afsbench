using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>Uma aba em pílula no topo da área.</summary>
/// <param name="Section">Parte da página que a aba mostra (Jogos: "agora", "overlay" ou "historico").</param>
public sealed record NavTab(string Title, ObservableObject Page, string? Section = null);

/// <summary>Um item do dock embaixo. <paramref name="IconKey"/> é o nome do ícone em Theme/Icons.axaml, sem "Icon.".</summary>
public sealed record NavArea(string Title, string IconKey, IReadOnlyList<NavTab> Tabs)
{
    /// <summary>Com uma aba só (Início), a área não mostra as pílulas.</summary>
    public bool HasTabs => Tabs.Count > 1;
}
