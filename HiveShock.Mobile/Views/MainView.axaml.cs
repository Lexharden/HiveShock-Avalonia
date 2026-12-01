using Avalonia;
using Avalonia.Controls;
using HiveShock.Mobile.Pages;

namespace HiveShock.Mobile.Views;

public partial class MainView : UserControl
{
    private bool _built;

    public MainView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        MobileStorage.Current = TopLevel.GetTopLevel(this);
    }

    protected override async void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_built || DataContext is null)
        {
            return;
        }

        // Cada pestaña empieza con su página raíz; las de detalle se apilan encima al abrirlas.
        _built = true;
        await LiveNav.PushAsync(new LivePage { DataContext = DataContext });
        await RulesNav.PushAsync(new RulesPage { DataContext = DataContext });
        await GameNav.PushAsync(new GamePage { DataContext = DataContext });
        await SettingsNav.PushAsync(new SettingsPage { DataContext = DataContext });
    }

    /// <summary>Lleva a la pestaña indicada (por ejemplo, desde un aviso en Directo hacia Ajustes).</summary>
    public void SelectTab(int index) => Tabs.SelectedIndex = index;
}
