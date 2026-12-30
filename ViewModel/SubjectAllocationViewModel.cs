using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class SubjectAllocationViewModel : BaseRoleViewModel
{
    private readonly Database _db;

    public SubjectAllocationViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<ExamModel> Exams { get; } = new();
    public ObservableCollection<DegreeModel> Degrees { get; } = new();
    public ObservableCollection<SemesterModel> Semesters { get; } = new();
    public ObservableCollection<SubjectModel> Subjects { get; } = new();
    public ObservableCollection<SubjectGroupModel> Groups { get; } = new();
    public ObservableCollection<TeacherModel> Teachers { get; } = new();

    // Filter dropdowns (with "View All" option)
    public ObservableCollection<ExamModel> FilterExams { get; } = new();
    public ObservableCollection<SubjectModel> FilterSubjects { get; } = new();
    public ObservableCollection<SubjectAllocationModel> Allocations { get; } = new();

    // Set Paper Info Form Fields
    [ObservableProperty] private ExamModel? selectedExam;
    [ObservableProperty] private DegreeModel? selectedDegree;
    [ObservableProperty] private SemesterModel? selectedSemester;
    [ObservableProperty] private SubjectModel? selectedSubject;
    [ObservableProperty] private SubjectGroupModel? selectedGroup;
    [ObservableProperty] private TeacherModel? selectedTeacher;
    [ObservableProperty] private DateTime selectedDate = DateTime.Today;
    [ObservableProperty] private TimeSpan paperStartTime = new(9, 0, 0);

    // View Section Filter Fields
    [ObservableProperty] private ExamModel? selectedFilterExam;
    [ObservableProperty] private SubjectModel? selectedFilterSubject;
    [ObservableProperty] private bool isBusy;

    public bool HasSelectedSubjectQuota => SelectedSubject != null && SelectedSubject.SubjectId > 0;

    public string SelectedSubjectQuotaText
    {
        get
        {
            if (SelectedSubject == null || SelectedSubject.SubjectId <= 0)
                return string.Empty;

            int required = SelectedSubject.CreditHours switch
            {
                2 => 30,
                3 => 40,
                4 => 50,
                _ => 0
            };

            return $"Credit Hours: {SelectedSubject.CreditHours} | Required Questions: {required}";
        }
    }

    partial void OnSelectedSubjectChanged(SubjectModel? value)
    {
        OnPropertyChanged(nameof(HasSelectedSubjectQuota));
        OnPropertyChanged(nameof(SelectedSubjectQuotaText));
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

            Exams.Clear();
            FilterExams.Clear();
            FilterExams.Add(new ExamModel { ExamId = 0, ExamCode = "View All" });
            foreach (var e in await _db.GetAllExamsAsync())
            {
                Exams.Add(e);
                FilterExams.Add(e);
            }
            SelectedFilterExam = FilterExams.FirstOrDefault();

            Degrees.Clear();
            foreach (var d in await _db.GetAllDegreesAsync()) Degrees.Add(d);

            Semesters.Clear();
            foreach (var sm in await _db.GetAllSemestersAsync()) Semesters.Add(sm);

            Subjects.Clear();
            FilterSubjects.Clear();
            FilterSubjects.Add(new SubjectModel { SubjectId = 0, SubjectName = "View All" });
            foreach (var s in await _db.GetSubjectsAsync())
            {
                Subjects.Add(s);
                FilterSubjects.Add(s);
            }
            SelectedFilterSubject = FilterSubjects.FirstOrDefault();

            Groups.Clear();
            foreach (var g in await _db.GetAllSubjectGroupsAsync()) Groups.Add(g);

            Teachers.Clear();
            foreach (var t in await _db.GetAllTeachersAsync()) Teachers.Add(t);

            await SearchAllocationsInternalAsync();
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

    [RelayCommand]
    private async Task AddPaperInfoAsync()
    {
        if (SelectedExam == null || SelectedDegree == null || SelectedSemester == null ||
            SelectedSubject == null || SelectedGroup == null || SelectedTeacher == null)
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Select Exam Code, Degree, Semester, Subject, Group, and Teacher.", "OK");
            return;
        }

        try
        {
            await _db.InsertSubjectAllocationAsync(
                SelectedExam.ExamId,
                SelectedDegree.DegreeId,
                SelectedSemester.SemesterId,
                SelectedSubject.SubjectId,
                SelectedGroup.GroupId,
                SelectedTeacher.TeacherId,
                SelectedDate,
                PaperStartTime,
                UserSession.CurrentUser?.Id);

            await Shell.Current.DisplayAlertAsync("Success", "Paper info allocated successfully.", "OK");
            await SearchAllocationsInternalAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Database Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private Task SearchAllocationsAsync() => SearchAllocationsInternalAsync();

    private async Task SearchAllocationsInternalAsync()
    {
        int? examId = SelectedFilterExam?.ExamId > 0 ? SelectedFilterExam.ExamId : null;
        int? subjectId = SelectedFilterSubject?.SubjectId > 0 ? SelectedFilterSubject.SubjectId : null;

        Allocations.Clear();
        foreach (var item in await _db.SearchSubjectAllocationsAsync(examId, subjectId))
            Allocations.Add(item);
    }

    [RelayCommand]
    private async Task ClearFiltersAsync()
    {
        SelectedFilterExam = FilterExams.FirstOrDefault();
        SelectedFilterSubject = FilterSubjects.FirstOrDefault();
        await SearchAllocationsInternalAsync();
    }

    [RelayCommand]
    private async Task ToggleLockAsync(SubjectAllocationModel item)
    {
        if (item == null) return;
        await _db.ToggleSubjectAllocationLockAsync(item.AllocationId);
        await SearchAllocationsInternalAsync();
    }

    [RelayCommand]
    private async Task DeleteAllocationAsync(SubjectAllocationModel item)
    {
        if (item == null) return;
        await _db.DeleteSubjectAllocationAsync(item.AllocationId);
        Allocations.Remove(item);
    }
}