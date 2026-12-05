using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;
using static Online_Exam.Models.DeviceNetworkHelper;

namespace Online_Exam.ViewModel;

public partial class CompileResultViewModel : BaseRoleViewModel
{
    private readonly Database _db;

    public CompileResultViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<ExamModel> Exams { get; } = new();
    public ObservableCollection<DegreeModel> Degrees { get; } = new();
    public ObservableCollection<SemesterModel> Semesters { get; } = new();
    public ObservableCollection<SubjectModel> Subjects { get; } = new();
    public ObservableCollection<SubjectGroupModel> Groups { get; } = new();

    public ObservableCollection<CompiledResultModel> DumpOtherResults { get; } = new();
    public ObservableCollection<CompiledResultModel> MarksWiseResults { get; } = new();

    // Page 3 — Dump Result Other Fields
    [ObservableProperty] private ExamModel? dumpExam;
    [ObservableProperty] private DegreeModel? dumpDegree;
    [ObservableProperty] private SemesterModel? dumpSemester;
    [ObservableProperty] private SubjectModel? dumpSubject;
    [ObservableProperty] private SubjectGroupModel? dumpGroup;

    // Page 4 — Generate Result Marks Wise Fields
    [ObservableProperty] private ExamModel? marksExam;
    [ObservableProperty] private DegreeModel? marksDegree;
    [ObservableProperty] private SemesterModel? marksSemester;
    [ObservableProperty] private SubjectModel? marksSubject;
    [ObservableProperty] private SubjectGroupModel? marksGroup;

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
    private async Task SubmitDumpOtherAsync()
    {
        if (DumpExam == null || DumpDegree == null || DumpSemester == null || DumpSubject == null || DumpGroup == null)
        {
            await Shell.Current.DisplayAlert("Validation", "Select Exam Code, Degree, Semester, Subject, and Group.", "OK");
            return;
        }

        try
        {
            var rows = await _db.CompileResultsAsync(
                DumpExam.ExamId, DumpDegree.DegreeId, DumpSemester.SemesterId,
                DumpSubject.SubjectId, DumpGroup.GroupId, "DumpOther", UserSession.CurrentUser?.Id);

            DumpOtherResults.Clear();
            foreach (var r in rows) DumpOtherResults.Add(r);
            await Shell.Current.DisplayAlert("Compiled", $"Dump Result generated for {rows.Count} student(s).", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Database Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task SubmitMarksWiseAsync()
    {
        if (MarksExam == null || MarksDegree == null || MarksSemester == null || MarksSubject == null || MarksGroup == null)
        {
            await Shell.Current.DisplayAlert("Validation", "Select Exam Code, Degree, Semester, Subject, and Group.", "OK");
            return;
        }

        try
        {
            var rows = await _db.CompileResultsAsync(
                MarksExam.ExamId, MarksDegree.DegreeId, MarksSemester.SemesterId,
                MarksSubject.SubjectId, MarksGroup.GroupId, "MarksWise", UserSession.CurrentUser?.Id);

            MarksWiseResults.Clear();
            foreach (var r in rows) MarksWiseResults.Add(r);
            await Shell.Current.DisplayAlert("Generated", $"Marks-Wise Result generated for {rows.Count} student(s).", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Database Error", ex.Message, "OK");
        }
    }
}