using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;

namespace Online_Exam.ViewModel;

public partial class BaseRoleViewModel : ObservableObject
{
    [ObservableProperty] private bool isAdmin;
    [ObservableProperty] private bool isTeacher;
    [ObservableProperty] private bool isStudent;
    [ObservableProperty] private bool canManageRecords;
    [ObservableProperty] private string currentRoleBadge = string.Empty;
    [ObservableProperty] private string currentUserHeader = string.Empty;

    protected void SyncRoleState()
    {
        var user = UserSession.CurrentUser;
        byte role = user?.Role ?? 0;

        IsAdmin = role == 1;
        IsTeacher = role == 2;
        IsStudent = role == 3;
        CanManageRecords = role == 1 || role == 2;

        CurrentRoleBadge = role switch
        {
            1 => "ROLE 1 • ADMIN",
            2 => "ROLE 2 • TEACHER",
            3 => "ROLE 3 • STUDENT",
            _ => "GUEST"
        };

        CurrentUserHeader = user != null
            ? $"{user.Name} ({user.RoleName})"
            : "Not Logged In";
    }

    protected async Task<bool> EnsureRoleAsync(params byte[] allowedRoles)
    {
        var user = UserSession.CurrentUser;
        if (user == null)
        {
            await Shell.Current.DisplayAlert("Session Expired", "Please log in again.", "OK");
            await Shell.Current.GoToAsync("//LoginPage");
            return false;
        }

        if (!allowedRoles.Contains(user.Role))
        {
            await Shell.Current.DisplayAlert("Access Denied", $"Your role ({user.RoleName}) cannot access this page.", "OK");
            await Shell.Current.GoToAsync("//DynamicDashboardPage");
            return false;
        }

        return true;
    }

    [RelayCommand]
    protected Task LogoutAsync()
    {
        UserSession.CurrentUser = null;
        UserSession.CurrentTeacher = null;
        UserSession.CurrentStudent = null;
        UserSession.SelectedPaper = null;
        UserSession.SelectedAvailablePaper = null;
        return Shell.Current.GoToAsync("//LoginPage");
    }
}