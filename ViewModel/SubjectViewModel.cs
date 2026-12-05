using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class SubjectViewModel : BaseRoleViewModel
{
    private readonly Database _db;
    private int? _editingSubjectId;

    public SubjectViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<DegreeModel> Degrees { get; } = new();
    public ObservableCollection<SemesterModel> Semesters { get; } = new();
    public ObservableCollection<SubjectModel> Subjects { get; } = new();

    [ObservableProperty] private string subjectCode = string.Empty;
    [ObservableProperty] private string subjectName = string.Empty;
    [ObservableProperty] private DegreeModel? selectedDegree;
    [ObservableProperty] private SemesterModel? selectedSemester;
    [ObservableProperty] private string buttonText = "Add";
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    public async Task LoadDataAsync()
    {
        if (IsBusy) return;
        SyncRoleState();
        if (!await EnsureRoleAsync(1)) return;

        try
        {
            IsBusy = true;

            Degrees.Clear();
            foreach (var d in await _db.GetAllDegreesAsync()) Degrees.Add(d);

            Semesters.Clear();
            foreach (var sm in await _db.GetAllSemestersAsync()) Semesters.Add(sm);

            Subjects.Clear();
            foreach (var s in await _db.GetSubjectsAsync()) Subjects.Add(s);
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
    private void EditSubject(SubjectModel item)
    {
        if (item == null) return;
        _editingSubjectId = item.SubjectId;
        SubjectCode = item.SubjectCode;
        SubjectName = item.SubjectName;
        SelectedDegree = Degrees.FirstOrDefault(d => d.DegreeId == item.DegreeId);
        SelectedSemester = Semesters.FirstOrDefault(s => s.SemesterId == item.SemesterId);
        ButtonText = "Update";
    }

    [RelayCommand]
    private void ResetSubject()
    {
        _editingSubjectId = null;
        SubjectCode = string.Empty;
        SubjectName = string.Empty;
        SelectedDegree = null;
        SelectedSemester = null;
        ButtonText = "Add";
    }

    [RelayCommand]
    private async Task SaveSubjectAsync()
    {
        if (string.IsNullOrWhiteSpace(SubjectCode) || string.IsNullOrWhiteSpace(SubjectName) ||
            SelectedDegree == null || SelectedSemester == null)
        {
            await Shell.Current.DisplayAlert("Validation", "Enter Subject Code, Subject Name, Degree, and Semester.", "OK");
            return;
        }

        try
        {
            if (_editingSubjectId.HasValue)
            {
                await _db.UpdateSubjectAsync(
                    _editingSubjectId.Value,
                    SubjectCode.Trim(),
                    SubjectName.Trim(),
                    SelectedDegree.DegreeId,
                    SelectedSemester.SemesterId);
            }
            else
            {
                await _db.InsertSubjectAsync(
                    SubjectCode.Trim(),
                    SubjectName.Trim(),
                    SelectedDegree.DegreeId,
                    SelectedSemester.SemesterId,
                    UserSession.CurrentUser?.Id);
            }

            ResetSubject();
            await LoadDataAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Database Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task DeleteSubjectAsync(SubjectModel item)
    {
        if (item == null) return;
        bool confirm = await Shell.Current.DisplayAlert("Delete Subject", $"Delete {item.SubjectName}?", "Yes", "Cancel");
        if (!confirm) return;

        try
        {
            await _db.DeleteSubjectAsync(item.SubjectId);
            Subjects.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Cannot Delete", ex.Message, "OK");
        }
    }
}