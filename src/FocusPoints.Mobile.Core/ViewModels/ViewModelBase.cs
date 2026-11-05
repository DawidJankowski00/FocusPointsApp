using CommunityToolkit.Mvvm.ComponentModel;
using FocusPoints.Mobile.Core.Services;

namespace FocusPoints.Mobile.Core.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _statusMessage;

    /// <summary>Wykonuje akcję API; błąd trafia do ErrorMessage zamiast wywracać widok.</summary>
    protected async Task<bool> RunAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (IsBusy)
        {
            return false;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;
        try
        {
            await action();
            return true;
        }
        catch (MobileApiException exception)
        {
            ErrorMessage = exception.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
