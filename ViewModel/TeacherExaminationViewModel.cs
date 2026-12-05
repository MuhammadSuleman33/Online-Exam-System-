using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using Online_Exam.View;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class TeacherExaminationViewModel : BaseRoleViewModel
{
    private readonly Database _db;

    public TeacherExaminationViewModel(Database db)
    {
        _db = db;
    }

    [ObservableProperty] private bool isBusy;

    // Lookups
    public ObservableCollection<ExamModel> Exams { get; } = new();
    public ObservableCollection<DegreeModel> Degrees { get; } = new();
    public ObservableCollection<SemesterModel> Semesters { get; } = new();
    public ObservableCollection<SubjectModel> Subjects { get; } = new();
    public ObservableCollection<SubjectGroupModel> Groups { get; } = new();

    // Lists
    public ObservableCollection<TeacherPaperItemModel> AddedPapers { get; } = new();
    public ObservableCollection<TeacherPaperItemModel> LockedPapers { get; } = new();
    public ObservableCollection<TeacherPaperItemModel> AttendancePapers { get; } = new();

    // Common Form Selections
    [ObservableProperty] private ExamModel? selectedExam;
    [ObservableProperty] private DegreeModel? selectedDegree;
    [ObservableProperty] private SemesterModel? selectedSemester;
    [ObservableProperty] private SubjectModel? selectedSubject;
    [ObservableProperty] private SubjectGroupModel? selectedGroup;

    // Upload Question Paper
    [ObservableProperty] private string selectedFileName = "No file chosen";
    private string? _selectedFilePath;

    // Try Run Password & Try Run Paper
    [ObservableProperty] private string tryRunPassword = string.Empty;

    // Copy Paper (Source & Target)
    [ObservableProperty] private TeacherPaperItemModel? sourcePaper;
    [ObservableProperty] private DegreeModel? copySourceDegree;
    [ObservableProperty] private SemesterModel? copySourceSemester;
    [ObservableProperty] private SubjectModel? copySourceSubject;

    [ObservableProperty] private DegreeModel? copyTargetDegree;
    [ObservableProperty] private SemesterModel? copyTargetSemester;
    [ObservableProperty] private SubjectModel? copyTargetSubject;
    [ObservableProperty] private SubjectGroupModel? copyTargetGroup;

    [RelayCommand]
    public async Task LoadDataAsync()
    {
        if (IsBusy) return;
        SyncRoleState();
        if (!await EnsureRoleAsync(2)) return;

        try
        {
            IsBusy = true;
            int? teacherId = UserSession.CurrentTeacher?.TeacherId;

            Exams.Clear();
            foreach (var e in await _db.GetAllExamsAsync()) Exams.Add(e);

            Degrees.Clear();
            foreach (var d in await _db.GetAllDegreesAsync()) Degrees.Add(d);

            Semesters.Clear();
            foreach (var s in await _db.GetAllSemestersAsync()) Semesters.Add(s);

            Subjects.Clear();
            foreach (var sub in await _db.GetSubjectsAsync()) Subjects.Add(sub);

            Groups.Clear();
            foreach (var g in await _db.GetSubjectGroupsAsync()) Groups.Add((SubjectGroupModel)g);

            await RefreshListsAsync(teacherId);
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

    private async Task RefreshListsAsync(int? teacherId)
    {
        var all = await _db.GetTeacherPapersAsync(teacherId);
        AddedPapers.Clear();
        foreach (var p in all) AddedPapers.Add(p);

        var locked = await _db.GetTeacherPapersAsync(teacherId, onlyLocked: true);
        LockedPapers.Clear();
        foreach (var p in locked) LockedPapers.Add(p);

        var att = await _db.GetTeacherPapersAsync(teacherId, onlyAttendance: true);
        AttendancePapers.Clear();
        foreach (var p in att) AttendancePapers.Add(p);
    }

    private TeacherPaperItemModel? ResolveMatchingPaper()
    {
        return AddedPapers.FirstOrDefault(p =>
            (SelectedExam == null || p.ExamId == SelectedExam.ExamId) &&
            (SelectedDegree == null || p.DegreeId == SelectedDegree.DegreeId) &&
            (SelectedSemester == null || p.SemesterId == SelectedSemester.SemesterId) &&
            (SelectedSubject == null || p.SubjectId == SelectedSubject.SubjectId) &&
            (SelectedGroup == null || p.GroupId == SelectedGroup.GroupId))
            ?? AddedPapers.FirstOrDefault();
    }

    // 1. Add Question Paper -> Submit
    [RelayCommand]
    private async Task SubmitAddPaperAsync()
    {
        if (SelectedExam == null || SelectedDegree == null || SelectedSemester == null || SelectedSubject == null)
        {
            await Shell.Current.DisplayAlert("Validation", "Please select Exam Code, Degree, Semester, and Subject.", "OK");
            return;
        }

        try
        {
            await _db.AddTeacherPaperAsync(
                SelectedExam.ExamId,
                SelectedDegree.DegreeId,
                SelectedSemester.SemesterId,
                SelectedSubject.SubjectId,
                SelectedGroup?.GroupId,
                UserSession.CurrentTeacher?.TeacherId,
                UserSession.CurrentUser?.Id);

            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Success", "Question paper added.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // 2. Upload Question Paper -> Choose Question Paper & Proceed
    [RelayCommand]
    private async Task ChooseQuestionPaperAsync()
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Choose Question Paper (.csv or .txt)"
            });
            if (file == null) return;

            _selectedFilePath = file.FullPath;
            SelectedFileName = file.FileName;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task ProceedUploadPaperAsync()
    {
        if (SelectedExam == null || SelectedDegree == null || SelectedSemester == null || SelectedSubject == null)
        {
            await Shell.Current.DisplayAlert("Validation", "Please select Exam Code, Degree, Semester, and Subject.", "OK");
            return;
        }

        if (string.IsNullOrWhiteSpace(_selectedFilePath) || !File.Exists(_selectedFilePath))
        {
            await Shell.Current.DisplayAlert("Validation", "Please choose a question paper file first.", "OK");
            return;
        }

        try
        {
            int paperId = await _db.AddTeacherPaperAsync(
                SelectedExam.ExamId,
                SelectedDegree.DegreeId,
                SelectedSemester.SemesterId,
                SelectedSubject.SubjectId,
                SelectedGroup?.GroupId,
                UserSession.CurrentTeacher?.TeacherId,
                UserSession.CurrentUser?.Id);

            using var reader = new StreamReader(_selectedFilePath);
            int order = 1;
            int count = 0;

            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("Question", StringComparison.OrdinalIgnoreCase))
                    continue;

                string[] parts = line.Contains('|') ? line.Split('|') : line.Split(',');
                if (parts.Length < 6) continue;

                await _db.AddPaperQuestionAsync(
                    paperId,
                    order++,
                    parts[0].Trim(),
                    parts[1].Trim(),
                    parts[2].Trim(),
                    parts[3].Trim(),
                    parts[4].Trim(),
                    parts[5].Trim());
                count++;
            }

            SelectedFileName = "No file chosen";
            _selectedFilePath = null;
            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Uploaded", $"Uploaded paper with {count} question(s).", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Upload Error", ex.Message, "OK");
        }
    }

    // 3. View Added Question Paper -> View button opens detail & edit page
    [RelayCommand]
    private async Task ViewPaperDetailAsync(TeacherPaperItemModel? paper)
    {
        if (paper == null) return;
        UserSession.SelectedTeacherPaper = paper;
        await Shell.Current.GoToAsync(nameof(ViewQuestionPaperPage));
    }

    // 4. Set Try Run Password -> Set Password
    [RelayCommand]
    private async Task SetPasswordAsync()
    {
        if (string.IsNullOrWhiteSpace(TryRunPassword))
        {
            await Shell.Current.DisplayAlert("Validation", "Please enter Try Run Password.", "OK");
            return;
        }

        var paper = ResolveMatchingPaper();
        if (paper == null)
        {
            await Shell.Current.DisplayAlert("Not Found", "No matching question paper found.", "OK");
            return;
        }

        try
        {
            await _db.SetTryRunPasswordAsync(paper.PaperId, TryRunPassword.Trim());
            TryRunPassword = string.Empty;
            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Saved", "Try Run Password set successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // 5. Try Run Paper -> Start Try Run
    [RelayCommand]
    private async Task StartTryRunAsync()
    {
        if (string.IsNullOrWhiteSpace(TryRunPassword))
        {
            await Shell.Current.DisplayAlert("Validation", "Please enter Try Run Password.", "OK");
            return;
        }

        var paper = ResolveMatchingPaper();
        if (paper == null)
        {
            await Shell.Current.DisplayAlert("Not Found", "No matching question paper found.", "OK");
            return;
        }

        try
        {
            await _db.StartTryRunPaperAsync(paper.PaperId, TryRunPassword.Trim());
            UserSession.SelectedTryRunPaper = new TeacherPaperItemModel
            {
                PaperId = paper.PaperId,
                ExamCode = paper.ExamCode,
                DegreeName = paper.DegreeName,
                SemesterNo = paper.SemesterNo,
                SubjectName = paper.SubjectName,
                GroupName = paper.GroupName,
                TryRunPassword = TryRunPassword.Trim()
            };
            TryRunPassword = string.Empty;
            await Shell.Current.GoToAsync(nameof(TryRunSessionPage));
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Try Run Error", ex.Message, "OK");
        }
    }

    // 6. Lock Paper -> Lock Paper
    [RelayCommand]
    private async Task LockPaperAsync()
    {
        var paper = ResolveMatchingPaper();
        if (paper == null)
        {
            await Shell.Current.DisplayAlert("Not Found", "No matching question paper found.", "OK");
            return;
        }

        bool confirm = await Shell.Current.DisplayAlert(
            "Lock Paper",
            $"Lock {paper.SubjectName} ({paper.ExamCode})? Editing will be prevented.",
            "Lock Paper",
            "Cancel");
        if (!confirm) return;

        try
        {
            await _db.LockTeacherPaperAsync(paper.PaperId);
            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Locked", "Paper locked successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // 7. Copy Paper -> Submit
    [RelayCommand]
    private async Task SubmitCopyPaperAsync()
    {
        var src = SourcePaper ?? AddedPapers.FirstOrDefault(p =>
            (CopySourceDegree == null || p.DegreeId == CopySourceDegree.DegreeId) &&
            (CopySourceSemester == null || p.SemesterId == CopySourceSemester.SemesterId) &&
            (CopySourceSubject == null || p.SubjectId == CopySourceSubject.SubjectId));

        if (src == null || CopyTargetDegree == null || CopyTargetSemester == null || CopyTargetSubject == null)
        {
            await Shell.Current.DisplayAlert("Validation", "Select source paper/fields and target Degree, Semester, and Subject.", "OK");
            return;
        }

        try
        {
            await _db.CopyTeacherPaperAsync(
                src.PaperId,
                CopyTargetDegree.DegreeId,
                CopyTargetSemester.SemesterId,
                CopyTargetSubject.SubjectId,
                CopyTargetGroup?.GroupId,
                UserSession.CurrentTeacher?.TeacherId,
                UserSession.CurrentUser?.Id);

            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Copied", "Paper copied successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // 8. Add Student Attendance -> Submit
    [RelayCommand]
    private async Task SubmitAttendanceAsync()
    {
        var paper = ResolveMatchingPaper();
        if (paper == null)
        {
            await Shell.Current.DisplayAlert("Not Found", "No matching question paper found.", "OK");
            return;
        }

        try
        {
            await _db.MarkPaperAttendanceAsync(paper.PaperId, UserSession.CurrentUser?.Id);
            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Saved", "Student attendance marked for paper.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }
}