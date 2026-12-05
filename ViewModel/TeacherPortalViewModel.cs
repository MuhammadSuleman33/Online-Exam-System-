using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using Online_Exam.View;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class TeacherPortalViewModel : BaseRoleViewModel
{
    private readonly Database _db;

    public TeacherPortalViewModel(Database db)
    {
        _db = db;
    }

    // Active Section Tab: "AddPaper", "UploadPaper", "ViewPapers", "TryRunPassword", "TryRunPaper", "LockPaper", "CopyPaper", "Attendance"
    [ObservableProperty] private string activeSection = "AddPaper";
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

    // Shared Selection Fields (1. Add, 2. Upload, 4. Set Try Run Password, 5. Try Run, 6. Lock, 8. Attendance)
    [ObservableProperty] private ExamModel? selectedExam;
    [ObservableProperty] private DegreeModel? selectedDegree;
    [ObservableProperty] private SemesterModel? selectedSemester;
    [ObservableProperty] private SubjectModel? selectedSubject;
    [ObservableProperty] private SubjectGroupModel? selectedGroup;

    // 2. Upload Question Paper
    [ObservableProperty] private string selectedUploadFileName = "No file chosen";
    private string? _selectedUploadFilePath;

    // 4 & 5. Try Run Password & Try Run Paper
    [ObservableProperty] private string tryRunPasswordInput = string.Empty;

    // 7. Copy Paper (Source + Target)
    [ObservableProperty] private TeacherPaperItemModel? sourcePaper;
    [ObservableProperty] private DegreeModel? copySourceDegree;
    [ObservableProperty] private SemesterModel? copySourceSemester;
    [ObservableProperty] private SubjectModel? copySourceSubject;

    [ObservableProperty] private DegreeModel? copyTargetDegree;
    [ObservableProperty] private SemesterModel? copyTargetSemester;
    [ObservableProperty] private SubjectModel? copyTargetSubject;
    [ObservableProperty] private SubjectGroupModel? copyTargetGroup;

    [RelayCommand]
    public async Task LoadPortalAsync()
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

            await RefreshPaperListsAsync(teacherId);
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

    private async Task RefreshPaperListsAsync(int? teacherId)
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

    [RelayCommand]
    private void SelectSection(string section)
    {
        if (!string.IsNullOrWhiteSpace(section))
            ActiveSection = section;
    }

    private TeacherPaperItemModel? FindMatchingPaper()
    {
        return AddedPapers.FirstOrDefault(p =>
            (SelectedExam == null || p.ExamId == SelectedExam.ExamId) &&
            (SelectedDegree == null || p.DegreeId == SelectedDegree.DegreeId) &&
            (SelectedSemester == null || p.SemesterId == SelectedSemester.SemesterId) &&
            (SelectedSubject == null || p.SubjectId == SelectedSubject.SubjectId) &&
            (SelectedGroup == null || p.GroupId == SelectedGroup.GroupId))
            ?? AddedPapers.FirstOrDefault();
    }

    // 1. Add Question Paper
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

            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Success", "Question paper added successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // 2. Upload Question Paper (File Picker + Proceed)
    [RelayCommand]
    private async Task ChooseQuestionPaperFileAsync()
    {
        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Choose Question Paper (.csv or .txt)"
            });
            if (result == null) return;

            _selectedUploadFilePath = result.FullPath;
            SelectedUploadFileName = result.FileName;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("File Picker Error", ex.Message, "OK");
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

        if (string.IsNullOrWhiteSpace(_selectedUploadFilePath) || !File.Exists(_selectedUploadFilePath))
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

            using var reader = new StreamReader(_selectedUploadFilePath);
            int order = 1;
            int imported = 0;

            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.StartsWith("Question", StringComparison.OrdinalIgnoreCase)) continue;

                // Expected CSV format: QuestionText|OptionA|OptionB|OptionC|OptionD|CorrectOption (or comma-separated if 6 parts)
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
                imported++;
            }

            SelectedUploadFileName = "No file chosen";
            _selectedUploadFilePath = null;
            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Upload Complete", $"Uploaded paper with {imported} question(s).", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Upload Error", ex.Message, "OK");
        }
    }

    // 3. View & Edit Question Paper -> Opens ViewQuestionPaperPage
    [RelayCommand]
    private async Task ViewPaperQuestionsAsync(TeacherPaperItemModel? paper)
    {
        if (paper == null) return;
        UserSession.SelectedTeacherPaper = paper;
        await Shell.Current.GoToAsync(nameof(ViewQuestionPaperPage));
    }

    // 4. Set Try Run Password
    [RelayCommand]
    private async Task SetTryRunPasswordAsync()
    {
        if (string.IsNullOrWhiteSpace(TryRunPasswordInput))
        {
            await Shell.Current.DisplayAlert("Validation", "Please enter a Try Run Password.", "OK");
            return;
        }

        var target = FindMatchingPaper();
        if (target == null)
        {
            await Shell.Current.DisplayAlert("Not Found", "No matching question paper found.", "OK");
            return;
        }

        try
        {
            await _db.SetTryRunPasswordAsync(target.PaperId, TryRunPasswordInput.Trim());
            TryRunPasswordInput = string.Empty;
            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Success", "Try Run Password set successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // 5. Start Try Run Paper
    [RelayCommand]
    private async Task StartTryRunAsync()
    {
        if (string.IsNullOrWhiteSpace(TryRunPasswordInput))
        {
            await Shell.Current.DisplayAlert("Validation", "Please enter the Try Run Password.", "OK");
            return;
        }

        var target = FindMatchingPaper();
        if (target == null)
        {
            await Shell.Current.DisplayAlert("Not Found", "No matching paper found.", "OK");
            return;
        }

        try
        {
            await _db.StartTryRunPaperAsync(target.PaperId, TryRunPasswordInput.Trim());
            UserSession.SelectedTryRunPaper = new TeacherPaperItemModel
            {
                PaperId = target.PaperId,
                ExamCode = target.ExamCode,
                DegreeName = target.DegreeName,
                SemesterNo = target.SemesterNo,
                SubjectName = target.SubjectName,
                GroupName = target.GroupName,
                TryRunPassword = TryRunPasswordInput.Trim()
            };
            TryRunPasswordInput = string.Empty;
            await Shell.Current.GoToAsync(nameof(TryRunSessionPage));
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Try Run Failed", ex.Message, "OK");
        }
    }

    // 6. Lock Paper
    [RelayCommand]
    private async Task LockPaperAsync()
    {
        var target = FindMatchingPaper();
        if (target == null)
        {
            await Shell.Current.DisplayAlert("Not Found", "No matching paper found to lock.", "OK");
            return;
        }

        bool confirm = await Shell.Current.DisplayAlert(
            "Lock Paper",
            $"Lock {target.SubjectName} ({target.ExamCode})? Editing will be disabled.",
            "Lock",
            "Cancel");
        if (!confirm) return;

        try
        {
            await _db.LockTeacherPaperAsync(target.PaperId);
            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Locked", "Question paper has been locked.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }

    // 7. Copy Paper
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

            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Copied", "Paper and questions copied to target selection.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Copy Error", ex.Message, "OK");
        }
    }

    // 8. Add Student Attendance
    [RelayCommand]
    private async Task SubmitAttendanceAsync()
    {
        var target = FindMatchingPaper();
        if (target == null)
        {
            await Shell.Current.DisplayAlert("Not Found", "No matching paper found.", "OK");
            return;
        }

        try
        {
            await _db.MarkPaperAttendanceAsync(target.PaperId, UserSession.CurrentUser?.Id);
            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlert("Attendance Marked", $"Attendance marked for {target.SubjectName} ({target.ExamCode}).", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }
}