using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class AddUserViewModel : BaseRoleViewModel
{
    private readonly Database _db;
    private int? _editingUserId;

    public AddUserViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<UserModel> Users { get; } = new();
    public ObservableCollection<SessionModel> Sessions { get; } = new();
    public ObservableCollection<DegreeModel> Degrees { get; } = new();
    public ObservableCollection<SemesterModel> Semesters { get; } = new();

    public List<string> UserTypes { get; } = new()
    {
        "1 - Admin",
        "2 - Teacher",
        "3 - Student",
        "4 - User"
    };

    [ObservableProperty] private string selectedUserType = "2 - Teacher";
    [ObservableProperty] private bool isTeacherFieldsVisible = true;
    [ObservableProperty] private bool isStudentFieldsVisible;

    // Common User Fields
    [ObservableProperty] private string fullName = string.Empty;
    [ObservableProperty] private string cnic = string.Empty;
    [ObservableProperty] private string password = string.Empty;
    [ObservableProperty] private string serverIp = DeviceNetworkHelper.GetLocalIpAddress();
    [ObservableProperty] private string saveButtonText = "Save User";

    // Teacher-Specific Fields (Role 2)
    [ObservableProperty] private string employeeNo = string.Empty;
    [ObservableProperty] private string department = string.Empty;

    // Student-Specific Fields (Role 3)
    [ObservableProperty] private string regNo = string.Empty;
    [ObservableProperty] private SessionModel? selectedSession;
    [ObservableProperty] private DegreeModel? selectedDegree;
    [ObservableProperty] private SemesterModel? selectedSemester;

    [ObservableProperty] private bool isBusy;

    partial void OnSelectedUserTypeChanged(string value)
    {
        byte role = ParseRole(value);
        IsTeacherFieldsVisible = role == 2;
        IsStudentFieldsVisible = role == 3;
    }

    private static byte ParseRole(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 4;
        if (text.StartsWith("1")) return 1;
        if (text.StartsWith("2")) return 2;
        if (text.StartsWith("3")) return 3;
        return 4;
    }

    [RelayCommand]
    public async Task LoadDataAsync()
    {
        if (IsBusy) return;
        SyncRoleState();
        if (!await EnsureRoleAsync(1)) return;

        try
        {
            IsBusy = true;

            Sessions.Clear();
            foreach (var s in await _db.GetAllSessionsAsync()) Sessions.Add(s);

            Degrees.Clear();
            foreach (var d in await _db.GetAllDegreesAsync()) Degrees.Add(d);

            Semesters.Clear();
            foreach (var sm in await _db.GetAllSemestersAsync()) Semesters.Add(sm);

            Users.Clear();
            foreach (var u in await _db.GetUsersByRoleAsync()) Users.Add(u);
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
    private void EditUser(UserModel item)
    {
        if (item == null) return;
        _editingUserId = item.Id;
        FullName = item.Name;
        Cnic = item.Cnic;
        Password = item.Password;
        ServerIp = string.IsNullOrWhiteSpace(item.ServerIp) ? DeviceNetworkHelper.GetLocalIpAddress() : item.ServerIp;
        SelectedUserType = item.Role switch
        {
            1 => "1 - Admin",
            2 => "2 - Teacher",
            3 => "3 - Student",
            _ => "4 - User"
        };
        SaveButtonText = "Update User";
    }

    [RelayCommand]
    private void ResetForm()
    {
        _editingUserId = null;
        FullName = string.Empty;
        Cnic = string.Empty;
        Password = string.Empty;
        EmployeeNo = string.Empty;
        Department = string.Empty;
        RegNo = string.Empty;
        SelectedSession = null;
        SelectedDegree = null;
        SelectedSemester = null;
        ServerIp = DeviceNetworkHelper.GetLocalIpAddress();
        SaveButtonText = "Save User";
    }

    [RelayCommand]
    private async Task SaveUserAsync()
    {
        if (string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Cnic) || string.IsNullOrWhiteSpace(Password))
        {
            await Shell.Current.DisplayAlert("Validation", "Name, CNIC, and Password are required.", "OK");
            return;
        }

        byte role = ParseRole(SelectedUserType);

        if (role == 2 && (string.IsNullOrWhiteSpace(EmployeeNo) || string.IsNullOrWhiteSpace(Department)))
        {
            await Shell.Current.DisplayAlert("Validation", "Employee No and Department are required for Teacher.", "OK");
            return;
        }

        if (role == 3 && (string.IsNullOrWhiteSpace(RegNo) || SelectedSession == null || SelectedDegree == null || SelectedSemester == null))
        {
            await Shell.Current.DisplayAlert("Validation", "Reg No, Session, Degree, and Semester are required for Student.", "OK");
            return;
        }

        try
        {
            if (_editingUserId.HasValue)
            {
                await _db.UpdateUnifiedUserAsync(
                    _editingUserId.Value,
                    FullName.Trim(),
                    Cnic.Trim(),
                    Password.Trim(),
                    role,
                    ServerIp.Trim());
            }
            else
            {
                await _db.InsertUnifiedUserAsync(
                    FullName.Trim(),
                    Cnic.Trim(),
                    Password.Trim(),
                    role,
                    ServerIp.Trim(),
                    UserSession.CurrentUser?.Id,
                    role == 2 ? EmployeeNo.Trim() : null,
                    role == 2 ? Department.Trim() : null,
                    role == 3 ? RegNo.Trim() : null,
                    role == 3 ? SelectedSession?.SessionId : null,
                    role == 3 ? SelectedDegree?.DegreeId : null,
                    role == 3 ? SelectedSemester?.SemesterId : null);
            }

            ResetForm();
            await LoadDataAsync();
            await Shell.Current.DisplayAlert("Success", "User saved successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Database Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task UploadBulkUsersAsync()
    {
        try
        {
            var fileResult = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select CSV or TXT File (Name,CNIC,Password,Role)"
            });
            if (fileResult == null) return;

            using var stream = await fileResult.OpenReadAsync();
            using var reader = new StreamReader(stream);
            int added = 0;

            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("Name", StringComparison.OrdinalIgnoreCase))
                    continue;

                var parts = line.Split(',');
                if (parts.Length < 4) continue;

                string name = parts[0].Trim();
                string cnicVal = parts[1].Trim();
                string passVal = parts[2].Trim();
                byte roleVal = byte.TryParse(parts[3].Trim(), out byte r) ? r : (byte)4;

                await _db.InsertUnifiedUserAsync(
                    name, cnicVal, passVal, roleVal,
                    DeviceNetworkHelper.GetLocalIpAddress(),
                    UserSession.CurrentUser?.Id,
                    null, null, null, null, null, null);
                added++;
            }

            await LoadDataAsync();
            await Shell.Current.DisplayAlert("Bulk Upload", $"Imported {added} user(s) successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Upload Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task DeleteUserAsync(UserModel item)
    {
        if (item == null) return;
        if (item.Id == UserSession.CurrentUser?.Id)
        {
            await Shell.Current.DisplayAlert("Blocked", "Cannot deactivate your own active Admin session.", "OK");
            return;
        }

        bool confirm = await Shell.Current.DisplayAlert("Deactivate User", $"Deactivate {item.Name}?", "Yes", "Cancel");
        if (!confirm) return;

        try
        {
            await _db.SoftDeleteUserAsync(item.Id);
            Users.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }
}