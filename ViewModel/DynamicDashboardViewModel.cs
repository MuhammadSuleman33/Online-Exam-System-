using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using Online_Exam.View;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class DynamicDashboardViewModel : ObservableObject
{
    private readonly Database _db;

    public DynamicDashboardViewModel(Database db)
    {
        _db = db;
    }

    // Role Visibility Flags (1 = Admin, 2 = Teacher, 3 = Student)
    [ObservableProperty] private bool isAdmin;
    [ObservableProperty] private bool isTeacher;
    [ObservableProperty] private bool isStudent;

    // Header & Banner Info
    [ObservableProperty] private string pageTitle = "Dashboard";
    [ObservableProperty] private string welcomeTitle = string.Empty;
    [ObservableProperty] private string subTitle = string.Empty;
    [ObservableProperty] private string roleBadgeText = string.Empty;
    [ObservableProperty] private bool isBusy;

    // Admin Counters & Collections
    [ObservableProperty] private int adminTeachersCount;
    [ObservableProperty] private int adminStudentsCount;
    [ObservableProperty] private int adminSubjectsCount;
    [ObservableProperty] private int adminPapersCount;
    public ObservableCollection<UserModel> SystemUsers { get; } = new();

    // Teacher Counters & Collections
    [ObservableProperty] private int teacherPapersCount;
    [ObservableProperty] private int teacherStudentsCount;
    public ObservableCollection<PaperModel> TeacherPapers { get; } = new();
    public ObservableCollection<StudentModel> TeacherStudents { get; } = new();

    // Student Counters & Collections
    [ObservableProperty] private int studentPapersCount;
    [ObservableProperty] private int studentSubjectsCount;
    public ObservableCollection<StudentAvailablePaperModel> StudentAvailablePapers { get; } = new();
    public ObservableCollection<SubjectModel> StudentSubjects { get; } = new();
    public ObservableCollection<TeacherModel> StudentTeachers { get; } = new();

    [RelayCommand]
    public async Task LoadDashboardAsync()
    {
        if (IsBusy || UserSession.CurrentUser == null) return;

        try
        {
            IsBusy = true;
            var user = UserSession.CurrentUser;

            IsAdmin = user.Role == 1;
            IsTeacher = user.Role == 2;
            IsStudent = user.Role == 3;

            if (IsAdmin)
            {
                PageTitle = "Admin Dashboard";
                RoleBadgeText = "ROLE 1 • ADMINISTRATOR";
                WelcomeTitle = $"Welcome, {user.Name}";
                SubTitle = $"Server IP: {user.ServerIp} | Status: Active";

                var teachers = await _db.GetAllTeachersAsync();
                var students = await _db.GetAllStudentsAsync();
                var subjects = await _db.GetSubjectsAsync();
                var papers = await _db.GetPapersListAsync();
                var users = await _db.GetUsersByRoleAsync();

                AdminTeachersCount = teachers.Count;
                AdminStudentsCount = students.Count;
                AdminSubjectsCount = subjects.Count;
                AdminPapersCount = papers.Count;

                SystemUsers.Clear();
                foreach (var u in users) SystemUsers.Add(u);
            }
            else if (IsTeacher)
            {
                PageTitle = "Teacher Dashboard";
                RoleBadgeText = "ROLE 2 • TEACHER";

                var t = UserSession.CurrentTeacher;
                WelcomeTitle = t != null ? $"Welcome, {t.Name}" : $"Welcome, {user.Name}";
                SubTitle = t != null ? $"Department: {t.Dept} | Emp No: {t.EmployeeNo}" : "Faculty Panel";

                if (t != null)
                {
                    var papers = await _db.GetPapersListAsync(createdBy: t.TeacherId);
                    TeacherPapers.Clear();
                    foreach (var p in papers) TeacherPapers.Add(p);
                    TeacherPapersCount = papers.Count;

                    var students = await _db.GetStudentsByTeacherAsync(t.TeacherId);
                    TeacherStudents.Clear();
                    foreach (var s in students) TeacherStudents.Add(s);
                    TeacherStudentsCount = students.Count;
                }
            }
            else if (IsStudent)
            {
                PageTitle = "Student Dashboard";
                RoleBadgeText = "ROLE 3 • STUDENT";

                var st = UserSession.CurrentStudent;
                WelcomeTitle = st != null ? $"{st.Name} ({st.RegNo})" : $"Welcome, {user.Name}";
                SubTitle = st != null ? $"{st.SessionName} | {st.DegreeName} — Semester {st.SemesterNo}" : "Student Exam Portal";

                if (st != null)
                {
                    var available = await _db.GetAvailablePapersForStudentAsync(st.StudentId);
                    StudentAvailablePapers.Clear();
                    foreach (var ap in available) StudentAvailablePapers.Add(ap);
                    StudentPapersCount = available.Count;

                    var subjects = await _db.GetSubjectsByStudentAsync(st.StudentId);
                    StudentSubjects.Clear();
                    foreach (var sub in subjects) StudentSubjects.Add(sub);
                    StudentSubjectsCount = subjects.Count;

                    var teachers = await _db.GetTeachersByStudentAsync(st.StudentId);
                    StudentTeachers.Clear();
                    foreach (var tc in teachers) StudentTeachers.Add(tc);
                }
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Dashboard Error", ex.Message, "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ==================== SAFE NAVIGATION HELPER ====================

    private async Task NavigateSafeAsync(string route)
    {
        try
        {
            await Shell.Current.GoToAsync(route);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Navigation Error", $"Could not open {route}:\n{ex.Message}", "OK");
        }
    }

    // ==================== ADMIN MODULE NAVIGATION ====================

    [RelayCommand]
    private Task GoToAddUserAsync() => NavigateSafeAsync(nameof(AddUserPage));

    [RelayCommand]
    private Task GoToExamCodeAsync() => NavigateSafeAsync(nameof(ExamCodePage));

    [RelayCommand]
    private Task GoToIpAddressAsync() => NavigateSafeAsync(nameof(IpAddressPage));

    [RelayCommand]
    private Task GoToSubjectAsync() => NavigateSafeAsync(nameof(ManageSubjectsPage));

    [RelayCommand]
    private Task GoToSubjectAllocationAsync() => NavigateSafeAsync(nameof(SubjectAllocationPage));

    [RelayCommand]
    private Task GoToCompileResultAsync() => NavigateSafeAsync(nameof(CompileResultPage));

    [RelayCommand]
    private Task GoToPaperDetailAsync() => NavigateSafeAsync(nameof(PaperDetailPage));

    [RelayCommand]
    private Task GoToUsersMonitoringAsync() => NavigateSafeAsync(nameof(UsersMonitoringPage));

    // ==================== ADMIN USER ACTIONS ====================

    [RelayCommand]
    private Task ViewUserAsync(UserModel item)
    {
        if (item == null) return Task.CompletedTask;
        return Shell.Current.DisplayAlert(
            "User Account Details",
            $"ID: {item.Id}\nName: {item.Name}\nCNIC: {item.Cnic}\nUser Type: {item.RoleName}\nServer IP: {item.ServerIp}\nAdded Date: {item.AddedDate:g}\nStatus: Active",
            "Close");
    }

    [RelayCommand]
    private Task EditUserRouteAsync(UserModel item)
    {
        if (item == null) return Task.CompletedTask;
        if (item.Role == 2 || item.Role == 3 || item.Role == 4)
            return NavigateSafeAsync(nameof(AddUserPage));
        return Shell.Current.DisplayAlert("Admin Account", "Super Admin profile is active.", "OK");
    }

    [RelayCommand]
    private async Task SoftDeleteUserAsync(UserModel item)
    {
        if (item == null) return;
        if (item.Id == UserSession.CurrentUser?.Id)
        {
            await Shell.Current.DisplayAlert("Action Blocked", "You cannot deactivate your own active Admin session.", "OK");
            return;
        }

        bool confirm = await Shell.Current.DisplayAlert(
            "Deactivate User",
            $"Deactivate {item.Name} ({item.RoleName})?",
            "Yes",
            "Cancel");
        if (!confirm) return;

        try
        {
            await _db.SoftDeleteUserAsync(item.Id);
            SystemUsers.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // ==================== TEACHER ACTIONS ====================

    [RelayCommand] private Task GoToAddQuestionPaperAsync() => NavigateSafeAsync(nameof(AddQuestionPaperPage));
    [RelayCommand] private Task GoToUploadQuestionPaperAsync() => NavigateSafeAsync(nameof(UploadQuestionPaperPage));
    [RelayCommand] private Task GoToViewQuestionPaperAsync() => NavigateSafeAsync(nameof(ViewAddedQuestionPapersPage));
    [RelayCommand] private Task GoToSetTryRunPasswordAsync() => NavigateSafeAsync(nameof(SetTryRunPasswordPage));
    [RelayCommand] private Task GoToTryRunPaperAsync() => NavigateSafeAsync(nameof(TryRunPaperPage));
    [RelayCommand] private Task GoToLockPaperAsync() => NavigateSafeAsync(nameof(LockPaperPage));
    [RelayCommand] private Task GoToCopyPaperAsync() => NavigateSafeAsync(nameof(CopyPaperPage));
    [RelayCommand] private Task GoToAddStudentAttendanceAsync() => NavigateSafeAsync(nameof(AddStudentAttendancePage));

    [RelayCommand]
    private async Task OpenTeacherPaperInPortalAsync(PaperModel paper)
    {
        if (paper == null) return;
        UserSession.SelectedTeacherPaper = new TeacherPaperItemModel
        {
            PaperId = paper.PaperId,
            ExamCode = paper.ExamCode,
            DegreeName = paper.DegreeName,
            SemesterNo = paper.SemesterNo,
            SubjectName = paper.SubjectName,
            QuestionCount = paper.QuestionCount
        };
        await NavigateSafeAsync(nameof(ViewQuestionPaperPage));
    }

    [RelayCommand]
    private Task ViewPaperAsync(PaperModel paper)
    {
        if (paper == null) return Task.CompletedTask;
        return Shell.Current.DisplayAlert(
            "Paper Details",
            $"Paper ID: {paper.PaperId}\nSubject: {paper.SubjectName}\nExam: {paper.ExamCode}\nSession: {paper.SessionName}\nDegree: {paper.DegreeName} (Sem {paper.SemesterNo})\nMCQs: {paper.QuestionCount}",
            "Close");
    }

    [RelayCommand]
    private async Task DeletePaperAsync(PaperModel paper)
    {
        if (paper == null || UserSession.CurrentTeacher == null) return;
        bool confirm = await Shell.Current.DisplayAlert(
            "Delete Paper",
            $"Delete {paper.SubjectName} ({paper.ExamCode})?",
            "Delete",
            "Cancel");
        if (!confirm) return;

        try
        {
            await _db.DeletePaperAsync(paper.PaperId, UserSession.CurrentTeacher.TeacherId);
            TeacherPapers.Remove(paper);
            TeacherPapersCount = TeacherPapers.Count;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Cannot Delete", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private Task ViewTeacherStudentAsync(StudentModel student)
    {
        if (student == null) return Task.CompletedTask;
        return Shell.Current.DisplayAlert(
            "Student Details",
            $"ID: {student.StudentId}\nReg No: {student.RegNo}\nName: {student.Name}\nDegree: {student.DegreeName} (Sem {student.SemesterNo})",
            "Close");
    }

    // ==================== STUDENT ACTIONS ====================

    [RelayCommand]
    private Task ViewStudentPaperDetailsAsync(StudentAvailablePaperModel paper)
    {
        if (paper == null) return Task.CompletedTask;
        return Shell.Current.DisplayAlert(
            "Exam Paper Info",
            $"Subject: {paper.SubjectName}\nExam Code: {paper.ExamCode}\nPaper ID: {paper.PaperId}\nStatus: Ready to Attempt",
            "Close");
    }

    // ==================== LOGOUT ====================

    [RelayCommand]
    private Task LogoutAsync()
    {
        UserSession.CurrentUser = null;
        UserSession.CurrentTeacher = null;
        UserSession.CurrentStudent = null;
        UserSession.SelectedPaper = null;
        UserSession.SelectedAvailablePaper = null;
        UserSession.SelectedTeacherPaper = null;
        UserSession.SelectedTryRunPaper = null;
        return NavigateSafeAsync("//LoginPage");
    }
}