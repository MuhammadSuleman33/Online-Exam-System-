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
    private List<TeacherAllocationScopeModel> _teacherAllocations = new();
    private bool _isApplyingCascade;

    public TeacherPortalViewModel(Database db)
    {
        _db = db;
    }

    // Active Section Tab: "AddPaper", "UploadPaper", "ViewPapers", "TryRunPassword", "TryRunPaper", "LockPaper", "CopyPaper", "Attendance"
    [ObservableProperty] private string activeSection = "AddPaper";
    [ObservableProperty] private bool isBusy;

    // Lookups (strictly scoped to teacher allocations)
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
            if (!teacherId.HasValue || teacherId.Value <= 0)
            {
                ClearAllocatedLookups();
                AddedPapers.Clear();
                LockedPapers.Clear();
                AttendancePapers.Clear();
                await Shell.Current.DisplayAlertAsync("Session", "Teacher allocation context is missing.", "OK");
                return;
            }

            Exams.Clear();
            foreach (var e in await _db.GetAllExamsAsync()) Exams.Add(e);

            _teacherAllocations = await _db.GetTeacherAllocatedScopesAsync(teacherId.Value);
            RebuildDegreesFromAllocations();

            await RefreshPaperListsAsync(teacherId);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ClearAllocatedLookups()
    {
        _isApplyingCascade = true;
        try
        {
            SelectedDegree = null;
            SelectedSemester = null;
            SelectedSubject = null;
            SelectedGroup = null;

            Degrees.Clear();
            Semesters.Clear();
            Subjects.Clear();
            Groups.Clear();
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    private void RebuildDegreesFromAllocations()
    {
        _isApplyingCascade = true;
        try
        {
            SelectedDegree = null;
            SelectedSemester = null;
            SelectedSubject = null;
            SelectedGroup = null;

            Degrees.Clear();
            Semesters.Clear();
            Subjects.Clear();
            Groups.Clear();

            var allocatedDegrees = _teacherAllocations
                .GroupBy(a => a.DegreeId)
                .Select(g => g.First())
                .OrderBy(a => a.DegreeName)
                .Select(a => new DegreeModel
                {
                    DegreeId = a.DegreeId,
                    DegreeName = a.DegreeName
                });

            foreach (var d in allocatedDegrees) Degrees.Add(d);
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    partial void OnSelectedDegreeChanged(DegreeModel? value)
    {
        if (_isApplyingCascade) return;

        _isApplyingCascade = true;
        try
        {
            SelectedSemester = null;
            SelectedSubject = null;
            SelectedGroup = null;

            Semesters.Clear();
            Subjects.Clear();
            Groups.Clear();

            if (value == null) return;

            var allocatedSemesters = _teacherAllocations
                .Where(a => a.DegreeId == value.DegreeId)
                .GroupBy(a => a.SemesterId)
                .Select(g => g.First())
                .OrderBy(a => a.SemesterNo)
                .Select(a => new SemesterModel
                {
                    SemesterId = a.SemesterId,
                    SemesterNo = a.SemesterNo
                });

            foreach (var s in allocatedSemesters) Semesters.Add(s);
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    partial void OnSelectedSemesterChanged(SemesterModel? value)
    {
        if (_isApplyingCascade) return;

        _isApplyingCascade = true;
        try
        {
            SelectedSubject = null;
            SelectedGroup = null;

            Subjects.Clear();
            Groups.Clear();

            if (SelectedDegree == null || value == null) return;

            var allocatedSubjects = _teacherAllocations
                .Where(a => a.DegreeId == SelectedDegree.DegreeId &&
                            a.SemesterId == value.SemesterId)
                .GroupBy(a => a.SubjectId)
                .Select(g => g.First())
                .OrderBy(a => a.SubjectName)
                .Select(a => new SubjectModel
                {
                    SubjectId = a.SubjectId,
                    SubjectCode = a.SubjectCode,
                    SubjectName = a.SubjectName,
                    DegreeId = a.DegreeId,
                    DegreeName = a.DegreeName,
                    SemesterId = a.SemesterId,
                    SemesterNo = a.SemesterNo
                });

            foreach (var sub in allocatedSubjects) Subjects.Add(sub);
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    partial void OnSelectedSubjectChanged(SubjectModel? value)
    {
        if (_isApplyingCascade) return;

        _isApplyingCascade = true;
        try
        {
            SelectedGroup = null;
            Groups.Clear();

            if (SelectedDegree == null || SelectedSemester == null || value == null) return;

            var allocatedGroups = _teacherAllocations
                .Where(a => a.DegreeId == SelectedDegree.DegreeId &&
                            a.SemesterId == SelectedSemester.SemesterId &&
                            a.SubjectId == value.SubjectId &&
                            a.GroupId.HasValue)
                .GroupBy(a => a.GroupId!.Value)
                .Select(g => g.First())
                .OrderBy(a => a.GroupName)
                .Select(a => new SubjectGroupModel
                {
                    GroupId = a.GroupId!.Value,
                    GroupName = a.GroupName
                });

            foreach (var g in allocatedGroups) Groups.Add(g);
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    private bool IsSelectionAllocated(int degreeId, int semesterId, int subjectId, int? groupId)
    {
        return _teacherAllocations.Any(a =>
            a.DegreeId == degreeId &&
            a.SemesterId == semesterId &&
            a.SubjectId == subjectId &&
            (!groupId.HasValue || a.GroupId == groupId));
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
        if (SelectedExam == null || SelectedDegree == null || SelectedSemester == null || SelectedSubject == null)
            return null;

        return AddedPapers.FirstOrDefault(p =>
            p.ExamId == SelectedExam.ExamId &&
            p.DegreeId == SelectedDegree.DegreeId &&
            p.SemesterId == SelectedSemester.SemesterId &&
            p.SubjectId == SelectedSubject.SubjectId &&
            (SelectedGroup == null || p.GroupId == SelectedGroup.GroupId));
    }

    // 1. Add Question Paper
    [RelayCommand]
    private async Task SubmitAddPaperAsync()
    {
        if (SelectedExam == null || SelectedDegree == null || SelectedSemester == null || SelectedSubject == null)
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Please select Exam Code, Degree, Semester, and Subject.", "OK");
            return;
        }

        if (!IsSelectionAllocated(SelectedDegree.DegreeId, SelectedSemester.SemesterId, SelectedSubject.SubjectId, SelectedGroup?.GroupId))
        {
            await Shell.Current.DisplayAlertAsync("Access Denied", "Selected Degree, Semester, Subject, or Group is not allocated to you.", "OK");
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
            await Shell.Current.DisplayAlertAsync("Success", "Question paper added successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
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
            await Shell.Current.DisplayAlertAsync("File Picker Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task ProceedUploadPaperAsync()
    {
        if (SelectedExam == null || SelectedDegree == null || SelectedSemester == null || SelectedSubject == null)
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Please select Exam Code, Degree, Semester, and Subject.", "OK");
            return;
        }

        if (!IsSelectionAllocated(SelectedDegree.DegreeId, SelectedSemester.SemesterId, SelectedSubject.SubjectId, SelectedGroup?.GroupId))
        {
            await Shell.Current.DisplayAlertAsync("Access Denied", "Selected Degree, Semester, Subject, or Group is not allocated to you.", "OK");
            return;
        }

        if (string.IsNullOrWhiteSpace(_selectedUploadFilePath) || !File.Exists(_selectedUploadFilePath))
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Please choose a question paper file first.", "OK");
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

            while (await reader.ReadLineAsync() is { } line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.StartsWith("Question", StringComparison.OrdinalIgnoreCase)) continue;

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
            await Shell.Current.DisplayAlertAsync("Upload Complete", $"Uploaded paper with {imported} question(s).", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Upload Error", ex.Message, "OK");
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
            await Shell.Current.DisplayAlertAsync("Validation", "Please enter a Try Run Password.", "OK");
            return;
        }

        var target = FindMatchingPaper();
        if (target == null)
        {
            await Shell.Current.DisplayAlertAsync("Not Found", "No matching allocated question paper found.", "OK");
            return;
        }

        try
        {
            await _db.SetTryRunPasswordAsync(target.PaperId, TryRunPasswordInput.Trim());
            TryRunPasswordInput = string.Empty;
            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlertAsync("Success", "Try Run Password set successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }

    // 5. Start Try Run Paper
    [RelayCommand]
    private async Task StartTryRunAsync()
    {
        if (string.IsNullOrWhiteSpace(TryRunPasswordInput))
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Please enter the Try Run Password.", "OK");
            return;
        }

        var target = FindMatchingPaper();
        if (target == null)
        {
            await Shell.Current.DisplayAlertAsync("Not Found", "No matching allocated paper found.", "OK");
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
            await Shell.Current.DisplayAlertAsync("Try Run Failed", ex.Message, "OK");
        }
    }

    // 6. Lock Paper
    [RelayCommand]
    private async Task LockPaperAsync()
    {
        var target = FindMatchingPaper();
        if (target == null)
        {
            await Shell.Current.DisplayAlertAsync("Not Found", "No matching allocated paper found to lock.", "OK");
            return;
        }

        bool confirm = await Shell.Current.DisplayAlertAsync(
            "Lock Paper",
            $"Lock {target.SubjectName} ({target.ExamCode})? Editing will be disabled.",
            "Lock",
            "Cancel");
        if (!confirm) return;

        try
        {
            await _db.LockTeacherPaperAsync(target.PaperId);
            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlertAsync("Locked", "Question paper has been locked.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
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
            await Shell.Current.DisplayAlertAsync("Validation", "Select source paper/fields and target Degree, Semester, and Subject.", "OK");
            return;
        }

        if (!IsSelectionAllocated(CopyTargetDegree.DegreeId, CopyTargetSemester.SemesterId, CopyTargetSubject.SubjectId, CopyTargetGroup?.GroupId))
        {
            await Shell.Current.DisplayAlertAsync("Access Denied", "Target Degree, Semester, Subject, or Group is not allocated to you.", "OK");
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
            await Shell.Current.DisplayAlertAsync("Copied", "Paper and questions copied to target selection.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Copy Error", ex.Message, "OK");
        }
    }

    // 8. Add Student Attendance
    [RelayCommand]
    private async Task SubmitAttendanceAsync()
    {
        var target = FindMatchingPaper();
        if (target == null)
        {
            await Shell.Current.DisplayAlertAsync("Not Found", "No matching allocated paper found.", "OK");
            return;
        }

        try
        {
            await _db.MarkPaperAttendanceAsync(target.PaperId, UserSession.CurrentUser?.Id);
            await RefreshPaperListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlertAsync("Attendance Marked", $"Attendance marked for {target.SubjectName} ({target.ExamCode}).", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }
}