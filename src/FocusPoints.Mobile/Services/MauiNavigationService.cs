using FocusPoints.Mobile.Core.Services;
using FocusPoints.Mobile.Views;

namespace FocusPoints.Mobile.Services;

public sealed class MauiNavigationService(IServiceProvider services) : INavigationService
{
    public Task GoToTasksAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        while (Shell.Current.Navigation.ModalStack.Count > 0)
        {
            await Shell.Current.Navigation.PopModalAsync();
        }

        await Shell.Current.GoToAsync("//tasks");
    });

    public Task ShowCreateTaskAsync() => MainThread.InvokeOnMainThreadAsync(() =>
        Shell.Current.Navigation.PushModalAsync(services.GetRequiredService<CreateTaskModalPage>()));

    public Task ShowHistoryAsync() => MainThread.InvokeOnMainThreadAsync(() =>
        Shell.Current.Navigation.PushAsync(services.GetRequiredService<HistoryPage>()));

    public Task CloseModalAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        if (Shell.Current.Navigation.ModalStack.Count > 0)
        {
            await Shell.Current.Navigation.PopModalAsync();
        }
    });

    public Task<bool> ConfirmAsync(string title, string message, string accept) =>
        MainThread.InvokeOnMainThreadAsync(() => Shell.Current.DisplayAlertAsync(title, message, accept, "Anuluj"));
}

public sealed class MauiMainThreadDispatcher : IMainThreadDispatcher
{
    public void Post(Action action) => MainThread.BeginInvokeOnMainThread(action);
}
