using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using static Online_Exam.Models.DeviceNetworkHelper;

namespace Online_Exam.ViewModel;

public partial class PaperDetailViewModel : BaseRoleViewModel
{
    private readonly Database _db;

    public PaperDetailViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<ExamModel> Exams { get; } = new();
    public ObservableCollection<DegreeModel> Degrees { get; } = new();
    public ObservableCollection<SemesterModel> Semesters { get; } = new();
    public ObservableCollection<SubjectModel> Subjects { get; } = new();
    public ObservableCollection<SubjectGroupModel> Groups { get; } = new();
    public ObservableCollection<PaperDetailModel> PapersList { get; } = new();

    // All Paper Page Filter Fields
    [ObservableProperty] private ExamModel? filterExam;
    [ObservableProperty] private DegreeModel? filterDegree;
    [ObservableProperty] private SemesterModel? filterSemester;
    [ObservableProperty] private SubjectModel? filterSubject;
    [ObservableProperty] private SubjectGroupModel? filterGroup;

    // Add Paper Page Fields
    [ObservableProperty] private ExamModel? addExam;
    [ObservableProperty] private DegreeModel? addDegree;
    [ObservableProperty] private SemesterModel? addSemester;
    [ObservableProperty] private SubjectModel? addSubject;
    [ObservableProperty] private SubjectGroupModel? addGroup;

    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    public async Task LoadLookupsAsync()
    {
        if (IsBusy) return;
        SyncRoleState();
        if (!await EnsureRoleAsync(1)) return;

        try
        {
            IsBusy = true;
            Exams.Clear();
            foreach (var e in await _db.GetAllExamsAsync()) Exams.Add(e);

            Degrees.Clear();
            foreach (var d in await _db.GetAllDegreesAsync()) Degrees.Add(d);

            Semesters.Clear();
            foreach (var s in await _db.GetAllSemestersAsync()) Semesters.Add(s);

            Subjects.Clear();
            foreach (var sub in await _db.GetSubjectsAsync()) Subjects.Add(sub);

            Groups.Clear();
            foreach (var g in await _db.GetAllSubjectGroupsAsync()) Groups.Add(g);

            PapersList.Clear();
            foreach (var p in await _db.FilterPaperDetailsAsync()) PapersList.Add(p);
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
    private async Task SubmitAllPaperFilterAsync()
    {
        try
        {
            var rows = await _db.FilterPaperDetailsAsync(
                FilterExam?.ExamId,
                FilterDegree?.DegreeId,
                FilterSemester?.SemesterId,
                FilterSubject?.SubjectId,
                FilterGroup?.GroupId);

            PapersList.Clear();
            foreach (var r in rows) PapersList.Add(r);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Database Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task SubmitAddPaperAsync()
    {
        if (AddExam == null || AddDegree == null || AddSemester == null || AddSubject == null || AddGroup == null)
        {
            await Shell.Current.DisplayAlert("Validation", "Select Exam Code, Degree, Semester, Subject, and Group.", "OK");
            return;
        }

        try
        {
            await _db.AddPaperDetailAsync(
                AddExam.ExamId, AddDegree.DegreeId, AddSemester.SemesterId, AddSubject.SubjectId, AddGroup.GroupId);

            await Shell.Current.DisplayAlert("Added", "Paper added successfully.", "OK");
            await SubmitAllPaperFilterAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Database Error", ex.Message, "OK");
        }
    }
}