namespace FocusPoints.Mobile.Core.Services;

/// <summary>Nawigacja i okna dialogowe bez zależności ViewModeli od Microsoft.Maui.Controls.</summary>
public interface INavigationService
{
    Task GoToTasksAsync();

    Task ShowCreateTaskAsync();

    Task ShowHistoryAsync();

    Task CloseModalAsync();

    Task<bool> ConfirmAsync(string title, string message, string accept);
}
