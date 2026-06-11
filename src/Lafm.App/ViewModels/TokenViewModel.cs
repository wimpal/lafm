using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Parsing;

namespace Lafm.App.ViewModels;

public sealed partial class TokenViewModel : ObservableObject
{
    private Func<IReadOnlyList<string>>? _getBlacklist;
    private bool _isKeyboardFocused;

    public Token Model { get; }

    public string Text => Model.Text;

    public bool IsOnBlacklist =>
        _getBlacklist is not null && TokenBlacklist.ContainsEntry(_getBlacklist(), Text);

    public void SetBlacklistProvider(Func<IReadOnlyList<string>> provider) => _getBlacklist = provider;

    public void NotifyBlacklistChanged() => OnPropertyChanged(nameof(IsOnBlacklist));

    public bool IsExcluded
    {
        get => Model.IsExcluded;
        set
        {
            if (Model.IsExcluded == value) return;
            Model.IsExcluded = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayStyle));
        }
    }

    public bool IsYear => Model.Kind == TokenKind.Year;

    public string DisplayStyle => IsExcluded ? "Excluded" : IsYear ? "Year" : "Included";

    public bool IsKeyboardFocused
    {
        get => _isKeyboardFocused;
        set
        {
            if (_isKeyboardFocused == value) return;
            _isKeyboardFocused = value;
            OnPropertyChanged();
        }
    }

    public void SetKeyboardFocused(bool focused) => IsKeyboardFocused = focused;

    public TokenViewModel(Token model) => Model = model;
}
