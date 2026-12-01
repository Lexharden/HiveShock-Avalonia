using Avalonia.Controls;
using HiveShock.Mobile.ViewModels;

namespace HiveShock.Mobile.Pages;

/// <summary>
/// Reglas: lo que hace cada regalo y evento. Los editores de un elemento (regalo, meta, catálogo) se abren como
/// páginas encima, con su flecha y el «atrás» del sistema.
/// </summary>
public partial class RulesPage : ContentPage
{
    private MainViewModel? _vm;

    public RulesPage()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm != null)
        {
            _vm.Gifts.EditRequested -= OnEditGift;
            _vm.Gifts.CatalogRequested -= OnCatalog;
            _vm.Gifts.CloseRequested -= OnClose;
            _vm.Events.EditGoalRequested -= OnEditGoal;
            _vm.Events.CloseRequested -= OnClose;
        }

        _vm = DataContext as MainViewModel;
        if (_vm != null)
        {
            _vm.Gifts.EditRequested += OnEditGift;
            _vm.Gifts.CatalogRequested += OnCatalog;
            _vm.Gifts.CloseRequested += OnClose;
            _vm.Events.EditGoalRequested += OnEditGoal;
            _vm.Events.CloseRequested += OnClose;
        }
    }

    private async void OnEditGift()
    {
        if (_vm is null || Navigation is null || IsTopOf<GiftEditorPage>())
        {
            return;
        }

        var editor = new GiftEditorPage { DataContext = _vm.Gifts };
        if (IsTopOf<CatalogPage>())
        {
            await Navigation.ReplaceAsync(editor);
        }
        else
        {
            await Navigation.PushAsync(editor);
        }
    }

    private async void OnCatalog()
    {
        if (_vm != null && Navigation != null)
        {
            await Navigation.PushAsync(new CatalogPage { DataContext = _vm.Gifts });
        }
    }

    private async void OnEditGoal()
    {
        if (_vm != null && Navigation != null)
        {
            await Navigation.PushAsync(new GoalEditorPage { DataContext = _vm.Events });
        }
    }

    private async void OnClose()
    {
        if (Navigation != null && Navigation.NavigationStack.Count > 1)
        {
            await Navigation.PopAsync();
        }
    }

    private bool IsTopOf<T>() => Navigation?.NavigationStack.LastOrDefault() is T;
}
