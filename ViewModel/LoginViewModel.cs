using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using Online_Exam.View;

namespace Online_Exam.ViewModel;

public partial class LoginViewModel : ObservableObject
{
    private readonly Database _db;

    public LoginViewModel(Database db)
    {
        _db = db;
    }

    [ObservableProperty]
    private string username = string.Empty;

    [ObservableProperty]
    private string password = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy) return;

        if (string.IsNullOrWhiteSpace(Username))
        {
            ErrorMessage = "Please enter your Username, Emp Code, or Reg No.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Please enter your Password.";
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            var user = await _db.LoginUnifiedUserAsync(Username.Trim());
            if (user == null || user.Password != Password)
            {
                ErrorMessage = "Invalid credentials or inactive account.";
                return;
            }

            UserSession.CurrentUser = user;
            UserSession.CurrentTeacher = null;
            UserSession.CurrentStudent = null;

            if (user.Role == 2 && user.TeacherId.HasValue)
            {
                UserSession.CurrentTeacher = await _db.GetTeacherByIdAsync(user.TeacherId.Value);
            }
            else if (user.Role == 3 && user.StudentId.HasValue)
            {
                UserSession.CurrentStudent = await _db.GetStudentByIdAsync(user.StudentId.Value);
            }

            if (user.Role is 1 or 2 or 3)
            {
                await Shell.Current.GoToAsync($"//{nameof(DynamicDashboardPage)}");
            }
            else
            {
                ErrorMessage = "Unrecognized user role.";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Database Error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}