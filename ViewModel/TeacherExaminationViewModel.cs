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
    private List<TeacherAllocationScopeModel> _teacherAllocations = new();
    private bool _isApplyingCascade;

    public TeacherExaminationViewModel(Database db)
    {
        _db = db;
    }

    [ObservableProperty] private bool isBusy;

    // Lookups (strictly scoped to teacher allocations)
    public ObservableCollection<ExamModel> Exams { get; } = new();
    public ObservableCollection<DegreeModel> Degrees { get; } = new();
    public ObservableCollection<SemesterModel> Semesters { get; } = new();
    public ObservableCollection<SubjectModel> Subjects { get; } = new();
    public ObservableCollection<SubjectGroupModel> Groups { get; } = new();

    // Copy Paper lookups (independent cascades for Source & Target)
    public ObservableCollection<DegreeModel> CopyDegrees { get; } = new();
    public ObservableCollection<SemesterModel> CopySourceSemesters { get; } = new();
    public ObservableCollection<SubjectModel> CopySourceSubjects { get; } = new();
    public ObservableCollection<SemesterModel> CopyTargetSemesters { get; } = new();
    public ObservableCollection<SubjectModel> CopyTargetSubjects { get; } = new();
    public ObservableCollection<SubjectGroupModel> CopyTargetGroups { get; } = new();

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

            await RefreshListsAsync(teacherId);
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

            CopySourceDegree = null;
            CopySourceSemester = null;
            CopySourceSubject = null;

            CopyTargetDegree = null;
            CopyTargetSemester = null;
            CopyTargetSubject = null;
            CopyTargetGroup = null;

            CopyDegrees.Clear();
            CopySourceSemesters.Clear();
            CopySourceSubjects.Clear();
            CopyTargetSemesters.Clear();
            CopyTargetSubjects.Clear();
            CopyTargetGroups.Clear();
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

            CopySourceDegree = null;
            CopySourceSemester = null;
            CopySourceSubject = null;

            CopyTargetDegree = null;
            CopyTargetSemester = null;
            CopyTargetSubject = null;
            CopyTargetGroup = null;

            CopyDegrees.Clear();
            CopySourceSemesters.Clear();
            CopySourceSubjects.Clear();
            CopyTargetSemesters.Clear();
            CopyTargetSubjects.Clear();
            CopyTargetGroups.Clear();

            var allocatedDegrees = _teacherAllocations
                .GroupBy(a => a.DegreeId)
                .Select(g => g.First())
                .OrderBy(a => a.DegreeName)
                .Select(a => new DegreeModel
                {
                    DegreeId = a.DegreeId,
                    DegreeName = a.DegreeName
                })
                .ToList();

            foreach (var d in allocatedDegrees)
            {
                Degrees.Add(d);
                CopyDegrees.Add(new DegreeModel { DegreeId = d.DegreeId, DegreeName = d.DegreeName });
            }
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
                    SemesterNo = a.SemesterNo,
                    CreditHours = a.CreditHours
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

    partial void OnCopySourceDegreeChanged(DegreeModel? value)
    {
        if (_isApplyingCascade) return;

        _isApplyingCascade = true;
        try
        {
            CopySourceSemester = null;
            CopySourceSubject = null;

            CopySourceSemesters.Clear();
            CopySourceSubjects.Clear();

            if (value == null) return;

            var semesters = _teacherAllocations
                .Where(a => a.DegreeId == value.DegreeId)
                .GroupBy(a => a.SemesterId)
                .Select(g => g.First())
                .OrderBy(a => a.SemesterNo)
                .Select(a => new SemesterModel
                {
                    SemesterId = a.SemesterId,
                    SemesterNo = a.SemesterNo
                });

            foreach (var s in semesters) CopySourceSemesters.Add(s);
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    partial void OnCopySourceSemesterChanged(SemesterModel? value)
    {
        if (_isApplyingCascade) return;

        _isApplyingCascade = true;
        try
        {
            CopySourceSubject = null;
            CopySourceSubjects.Clear();

            if (CopySourceDegree == null || value == null) return;

            var subjects = _teacherAllocations
                .Where(a => a.DegreeId == CopySourceDegree.DegreeId &&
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
                    SemesterNo = a.SemesterNo,
                    CreditHours = a.CreditHours
                });

            foreach (var sub in subjects) CopySourceSubjects.Add(sub);
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    partial void OnCopyTargetDegreeChanged(DegreeModel? value)
    {
        if (_isApplyingCascade) return;

        _isApplyingCascade = true;
        try
        {
            CopyTargetSemester = null;
            CopyTargetSubject = null;
            CopyTargetGroup = null;

            CopyTargetSemesters.Clear();
            CopyTargetSubjects.Clear();
            CopyTargetGroups.Clear();

            if (value == null) return;

            var semesters = _teacherAllocations
                .Where(a => a.DegreeId == value.DegreeId)
                .GroupBy(a => a.SemesterId)
                .Select(g => g.First())
                .OrderBy(a => a.SemesterNo)
                .Select(a => new SemesterModel
                {
                    SemesterId = a.SemesterId,
                    SemesterNo = a.SemesterNo
                });

            foreach (var s in semesters) CopyTargetSemesters.Add(s);
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    partial void OnCopyTargetSemesterChanged(SemesterModel? value)
    {
        if (_isApplyingCascade) return;

        _isApplyingCascade = true;
        try
        {
            CopyTargetSubject = null;
            CopyTargetGroup = null;

            CopyTargetSubjects.Clear();
            CopyTargetGroups.Clear();

            if (CopyTargetDegree == null || value == null) return;

            var subjects = _teacherAllocations
                .Where(a => a.DegreeId == CopyTargetDegree.DegreeId &&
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
                    SemesterNo = a.SemesterNo,
                    CreditHours = a.CreditHours
                });

            foreach (var sub in subjects) CopyTargetSubjects.Add(sub);
        }
        finally
        {
            _isApplyingCascade = false;
        }
    }

    partial void OnCopyTargetSubjectChanged(SubjectModel? value)
    {
        if (_isApplyingCascade) return;

        _isApplyingCascade = true;
        try
        {
            CopyTargetGroup = null;
            CopyTargetGroups.Clear();

            if (CopyTargetDegree == null || CopyTargetSemester == null || value == null) return;

            var groups = _teacherAllocations
                .Where(a => a.DegreeId == CopyTargetDegree.DegreeId &&
                            a.SemesterId == CopyTargetSemester.SemesterId &&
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

            foreach (var g in groups) CopyTargetGroups.Add(g);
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

    private int ResolveCreditHours(int subjectId, int? fallbackCreditHours = null)
    {
        if (fallbackCreditHours is 2 or 3 or 4)
            return fallbackCreditHours.Value;

        var scope = _teacherAllocations.FirstOrDefault(a => a.SubjectId == subjectId);
        return scope?.CreditHours ?? 0;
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
        if (SelectedExam == null || SelectedDegree == null || SelectedSemester == null || SelectedSubject == null)
            return null;

        return AddedPapers.FirstOrDefault(p =>
            p.ExamId == SelectedExam.ExamId &&
            p.DegreeId == SelectedDegree.DegreeId &&
            p.SemesterId == SelectedSemester.SemesterId &&
            p.SubjectId == SelectedSubject.SubjectId &&
            (SelectedGroup == null || p.GroupId == SelectedGroup.GroupId));
    }

    // 1. Add Question Paper -> Submit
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
            int newPaperId = await _db.AddTeacherPaperAsync(
                SelectedExam.ExamId,
                SelectedDegree.DegreeId,
                SelectedSemester.SemesterId,
                SelectedSubject.SubjectId,
                SelectedGroup?.GroupId,
                UserSession.CurrentTeacher?.TeacherId,
                UserSession.CurrentUser?.Id);

            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);

            if (newPaperId <= 0)
            {
                newPaperId = AddedPapers
                    .FirstOrDefault(p =>
                        p.ExamId == SelectedExam.ExamId &&
                        p.DegreeId == SelectedDegree.DegreeId &&
                        p.SemesterId == SelectedSemester.SemesterId &&
                        p.SubjectId == SelectedSubject.SubjectId &&
                        (SelectedGroup == null || p.GroupId == SelectedGroup.GroupId))
                    ?.PaperId ?? 0;
            }

            if (newPaperId > 0)
            {
                int creditHours = ResolveCreditHours(SelectedSubject.SubjectId, SelectedSubject.CreditHours);
                int required = QuestionQuotaHelper.GetRequiredQuestions(creditHours);

                UserSession.ActiveQuestionPaperId = newPaperId;
                UserSession.ActiveQuestionPaperCreditHours = creditHours;
                UserSession.ActiveQuestionPaperTitle = required > 0
                    ? $"{SelectedSubject.SubjectName} - {SelectedExam.ExamCode} ({creditHours} CH / {required} MCQs)"
                    : $"{SelectedSubject.SubjectName} - {SelectedExam.ExamCode}";

                await Shell.Current.GoToAsync($"{nameof(AddQuestionEntryPage)}?paperId={newPaperId}");
            }
            else
            {
                await Shell.Current.DisplayAlertAsync("Success", "Question paper added.", "OK");
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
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
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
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

        if (string.IsNullOrWhiteSpace(_selectedFilePath) || !File.Exists(_selectedFilePath))
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Please choose a question paper file first.", "OK");
            return;
        }

        try
        {
            var parsedQuestions = new List<(string Question, string A, string B, string C, string D, string Answer)>();

            using var reader = new StreamReader(_selectedFilePath);
            while (await reader.ReadLineAsync() is { } line)
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("Question", StringComparison.OrdinalIgnoreCase))
                    continue;

                string[] parts = line.Contains('|') ? line.Split('|') : line.Split(',');
                if (parts.Length < 6) continue;

                parsedQuestions.Add((
                    parts[0].Trim(),
                    parts[1].Trim(),
                    parts[2].Trim(),
                    parts[3].Trim(),
                    parts[4].Trim(),
                    parts[5].Trim()));
            }

            int creditHours = ResolveCreditHours(SelectedSubject.SubjectId, SelectedSubject.CreditHours);
            if (!await QuestionQuotaHelper.ValidateQuotaAsync(parsedQuestions.Count, creditHours, "Upload Question Paper"))
                return;

            int paperId = await _db.AddTeacherPaperAsync(
                SelectedExam.ExamId,
                SelectedDegree.DegreeId,
                SelectedSemester.SemesterId,
                SelectedSubject.SubjectId,
                SelectedGroup?.GroupId,
                UserSession.CurrentTeacher?.TeacherId,
                UserSession.CurrentUser?.Id);

            int order = 1;
            foreach (var q in parsedQuestions)
            {
                await _db.AddPaperQuestionAsync(
                    paperId,
                    order++,
                    q.Question,
                    q.A,
                    q.B,
                    q.C,
                    q.D,
                    q.Answer);
            }

            SelectedFileName = "No file chosen";
            _selectedFilePath = null;
            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlertAsync("Uploaded", $"Uploaded paper with {parsedQuestions.Count} question(s).", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Upload Error", ex.Message, "OK");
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
            await Shell.Current.DisplayAlertAsync("Validation", "Please enter Try Run Password.", "OK");
            return;
        }

        var paper = ResolveMatchingPaper();
        if (paper == null)
        {
            await Shell.Current.DisplayAlertAsync("Not Found", "No matching allocated question paper found.", "OK");
            return;
        }

        int creditHours = ResolveCreditHours(paper.SubjectId, paper.CreditHours);
        if (!await QuestionQuotaHelper.ValidateQuotaAsync(paper.QuestionCount, creditHours, "Try Run Password"))
            return;

        try
        {
            await _db.SetTryRunPasswordAsync(paper.PaperId, TryRunPassword.Trim());
            TryRunPassword = string.Empty;
            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlertAsync("Saved", "Try Run Password set successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }

    // 5. Try Run Paper -> Start Try Run
    [RelayCommand]
    private async Task StartTryRunAsync()
    {
        if (string.IsNullOrWhiteSpace(TryRunPassword))
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Please enter Try Run Password.", "OK");
            return;
        }

        var paper = ResolveMatchingPaper();
        if (paper == null)
        {
            await Shell.Current.DisplayAlertAsync("Not Found", "No matching allocated paper found.", "OK");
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
            await Shell.Current.DisplayAlertAsync("Try Run Error", ex.Message, "OK");
        }
    }

    // 6. Lock Paper -> Lock Paper
    [RelayCommand]
    private async Task LockPaperAsync()
    {
        var paper = ResolveMatchingPaper();
        if (paper == null)
        {
            await Shell.Current.DisplayAlertAsync("Not Found", "No matching allocated paper found.", "OK");
            return;
        }

        bool confirm = await Shell.Current.DisplayAlertAsync(
            "Lock Paper",
            $"Lock {paper.SubjectName} ({paper.ExamCode})? Editing will be prevented.",
            "Lock Paper",
            "Cancel");
        if (!confirm) return;

        try
        {
            await _db.LockTeacherPaperAsync(paper.PaperId);
            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlertAsync("Locked", "Paper locked successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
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
            await Shell.Current.DisplayAlertAsync("Validation", "Select source paper/fields and target Degree, Semester, and Subject.", "OK");
            return;
        }

        if (!IsSelectionAllocated(CopyTargetDegree.DegreeId, CopyTargetSemester.SemesterId, CopyTargetSubject.SubjectId, CopyTargetGroup?.GroupId))
        {
            await Shell.Current.DisplayAlertAsync("Access Denied", "Target Degree, Semester, Subject, or Group is not allocated to you.", "OK");
            return;
        }

        int targetCreditHours = ResolveCreditHours(CopyTargetSubject.SubjectId, CopyTargetSubject.CreditHours);
        if (!await QuestionQuotaHelper.ValidateQuotaAsync(src.QuestionCount, targetCreditHours, "Copy Paper"))
            return;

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
            await Shell.Current.DisplayAlertAsync("Copied", "Paper copied successfully.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }

    // 8. Add Student Attendance -> Submit
    [RelayCommand]
    private async Task SubmitAttendanceAsync()
    {
        var paper = ResolveMatchingPaper();
        if (paper == null)
        {
            await Shell.Current.DisplayAlertAsync("Not Found", "No matching allocated paper found.", "OK");
            return;
        }

        try
        {
            await _db.MarkPaperAttendanceAsync(paper.PaperId, UserSession.CurrentUser?.Id);
            await RefreshListsAsync(UserSession.CurrentTeacher?.TeacherId);
            await Shell.Current.DisplayAlertAsync("Saved", "Student attendance marked for paper.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }
}