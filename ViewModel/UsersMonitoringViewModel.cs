using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;
using static Online_Exam.Models.DeviceNetworkHelper;

namespace Online_Exam.ViewModel;

public partial class UsersMonitoringViewModel : BaseRoleViewModel
{
    private readonly Database _db;

    public UsersMonitoringViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<UserMonitoringModel> DisplayedUsers { get; } = new();

    [ObservableProperty] private bool isCurrentTabSelected = true;
    [ObservableProperty] private bool isAllTabSelected;
    [ObservableProperty] private string activeTabHeader = "Current Users (Active Exam Sessions)";
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    public async Task LoadTabAsync()
    {
        if (IsBusy) return;
        SyncRoleState();
        if (!await EnsureRoleAsync(1)) return;

        try
        {
            IsBusy = true;
            var rows = await _db.GetUsersMonitoringAsync(onlyCurrent: IsCurrentTabSelected);
            DisplayedUsers.Clear();
            foreach (var r in rows) DisplayedUsers.Add(r);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SelectCurrentUsersTabAsync()
    {
        IsCurrentTabSelected = true;
        IsAllTabSelected = false;
        ActiveTabHeader = "Current Users (Active Exam Sessions)";
        await LoadTabAsync();
    }

    [RelayCommand]
    private async Task SelectAllUsersTabAsync()
    {
        IsCurrentTabSelected = false;
        IsAllTabSelected = true;
        ActiveTabHeader = "All Users (All Exam Attempts)";
        await LoadTabAsync();
    }
}