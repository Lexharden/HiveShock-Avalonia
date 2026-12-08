using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Un paso del tutorial.</summary>
/// <param name="TitleKey">Clave del título de la tarjeta.</param>
/// <param name="BodyKey">Clave de la explicación (2–4 frases, en tono de «tú»).</param>
/// <param name="Target">Clave <c>ctl:Tour.Key</c> a resaltar; null = tarjeta centrada sin resaltar nada.</param>
/// <param name="Enter">Qué hacer antes de mostrar el paso (normalmente navegar a una página).</param>
/// <param name="SelectTab">Clave de un TabItem que se selecciona antes de buscar el objetivo.</param>
public sealed record TutorialStep(
    string TitleKey,
    string BodyKey,
    string? Target = null,
    Action<MainViewModel>? Enter = null,
    string? SelectTab = null);

/// <summary>
/// Tutorial guiado por toda la app. Se abre solo la primera vez (<see cref="Services.UiPreferences.TutorialCompleted"/>)
/// y se puede repetir desde Ayuda o Preferencias. La vista (<c>TourOverlay</c>) resalta el objetivo de cada paso.
/// </summary>
public sealed partial class TutorialViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public TutorialViewModel(MainViewModel shell)
    {
        _shell = shell;
        Steps = BuildSteps();
    }

    public IReadOnlyList<TutorialStep> Steps { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Current), nameof(Title), nameof(Body), nameof(StepText), nameof(Progress),
        nameof(CanGoBack), nameof(IsLast), nameof(NextLabel))]
    private int _index;

    [ObservableProperty] private bool _isOpen;

    public TutorialStep Current => Steps[Math.Clamp(Index, 0, Steps.Count - 1)];
    public string Title => Loc.T(Current.TitleKey);
    public string Body => Loc.T(Current.BodyKey);
    public string StepText => Loc.T("tutorial.step_of", Index + 1, Steps.Count);
    public double Progress => (Index + 1) * 100.0 / Steps.Count;
    public bool CanGoBack => Index > 0;
    public bool IsLast => Index == Steps.Count - 1;
    public string NextLabel => Index == 0 ? Loc.T("tutorial.start") : IsLast ? Loc.T("tutorial.finish") : Loc.T("tutorial.next");

    /// <summary>Se dispara al entrar en un paso, después de navegar: la vista busca y resalta el objetivo.</summary>
    public event Action<TutorialStep>? StepEntered;

    /// <summary>Al arrancar la app: solo si nunca se vio.</summary>
    public void StartIfFirstRun()
    {
        if (!_shell.Prefs.TutorialCompleted)
        {
            Start();
        }
    }

    [RelayCommand]
    private void Start()
    {
        IsOpen = true;
        GoTo(0);
    }

    [RelayCommand]
    private void Next()
    {
        if (IsLast)
        {
            Finish();
            return;
        }

        GoTo(Index + 1);
    }

    [RelayCommand]
    private void Back()
    {
        if (CanGoBack)
        {
            GoTo(Index - 1);
        }
    }

    /// <summary>Saltar o terminar cuentan igual: no se vuelve a abrir solo.</summary>
    [RelayCommand]
    private void Finish()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        _shell.Prefs.TutorialCompleted = true;
        _shell.Prefs.Save();
        _shell.GoStudio();
    }

    private void GoTo(int index)
    {
        Index = index;
        Current.Enter?.Invoke(_shell);
        StepEntered?.Invoke(Current);
    }

    /// <summary>
    /// Navega solo si no está ya en esa página: GoTikTok/GoTwitch releen regalos, catálogo y perfil de disco,
    /// y repetirlo en cada paso sería lento y movería la selección del editor que se está enseñando.
    /// </summary>
    private static Action<MainViewModel> Page(string key, Action<MainViewModel> go) =>
        shell =>
        {
            if (shell.CurrentPageKey != key)
            {
                go(shell);
            }
        };

    private static IReadOnlyList<TutorialStep> BuildSteps() =>
    [
        new("tutorial.welcome.title", "tutorial.welcome.body",
            Enter: Page("studio", s => s.GoStudio())),

        new("tutorial.menu.title", "tutorial.menu.body",
            Target: "nav", Enter: Page("studio", s => s.GoStudio())),

        new("tutorial.game.title", "tutorial.game.body",
            Target: "studio.games", Enter: Page("studio", s => s.GoStudio()), SelectTab: "studio.tab.live"),

        new("tutorial.session.title", "tutorial.session.body",
            Target: "studio.session", Enter: Page("studio", s => s.GoStudio()), SelectTab: "studio.tab.live"),

        new("tutorial.overlays.title", "tutorial.overlays.body",
            Target: "studio.overlays", Enter: Page("studio", s => s.GoStudio()), SelectTab: "studio.tab.overlays"),

        new("tutorial.connect.title", "tutorial.connect.body",
            Target: "sidebar.connect", Enter: Page("studio", s => s.GoStudio()), SelectTab: "studio.tab.live"),

        new("tutorial.tiktok_account.title", "tutorial.tiktok_account.body",
            Target: "tiktok.account", Enter: Page("tiktok", s => s.GoTikTok())),

        new("tutorial.gifts.title", "tutorial.gifts.body",
            Target: "tiktok.gifts.list", Enter: Page("tiktok", s => s.GoTikTok()), SelectTab: "tiktok.tab.gifts"),

        new("tutorial.gift_editor.title", "tutorial.gift_editor.body",
            Target: "tiktok.gifts.editor", Enter: Page("tiktok", s => s.GoTikTok()), SelectTab: "tiktok.tab.gifts"),

        new("tutorial.catalog.title", "tutorial.catalog.body",
            Target: "tiktok.catalog", Enter: Page("tiktok", s => s.GoTikTok()), SelectTab: "tiktok.tab.catalog"),

        new("tutorial.chat.title", "tutorial.chat.body",
            Target: "tiktok.chat", Enter: Page("tiktok", s => s.GoTikTok()), SelectTab: "tiktok.tab.chat"),

        new("tutorial.events.title", "tutorial.events.body",
            Target: "tiktok.events", Enter: Page("tiktok", s => s.GoTikTok()), SelectTab: "tiktok.tab.events"),

        new("tutorial.goals.title", "tutorial.goals.body",
            Target: "tiktok.goals", Enter: Page("tiktok", s => s.GoTikTok()), SelectTab: "tiktok.tab.goals"),

        new("tutorial.twitch.title", "tutorial.twitch.body",
            Target: "twitch.account", Enter: Page("twitch", s => s.GoTwitch())),

        new("tutorial.moderation.title", "tutorial.moderation.body",
            Target: "mod.viewers", Enter: Page("moderacion", s => s.GoModeration())),

        new("tutorial.keys.title", "tutorial.keys.body",
            Target: "keys.list", Enter: Page("teclas", s => s.GoKeyMacros())),

        new("tutorial.pause.title", "tutorial.pause.body",
            Target: "titlebar.pause", Enter: Page("studio", s => s.GoStudio())),

        new("tutorial.activity.title", "tutorial.activity.body",
            Target: "titlebar.activity", Enter: Page("studio", s => s.GoStudio())),

        new("tutorial.prefs.title", "tutorial.prefs.body",
            Target: "titlebar.prefs", Enter: Page("studio", s => s.GoStudio())),

        new("tutorial.done.title", "tutorial.done.body",
            Target: "nav.help", Enter: Page("studio", s => s.GoStudio())),
    ];
}
