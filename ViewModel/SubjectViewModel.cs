using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class SubjectViewModel : BaseRoleViewModel
{
    private readonly Database _db;
    private readonly List<SubjectModel> _allSubjects = new();
    private int? _editingSubjectId;

    public SubjectViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<DegreeModel> Degrees { get; } = new();
    public ObservableCollection<SemesterModel> Semesters { get; } = new();
    public ObservableCollection<SubjectModel> Subjects { get; } = new();
    public List<int> CreditHourOptions { get; } = new() { 2, 3, 4 };

    [ObservableProperty] private string subjectCode = string.Empty;
    [ObservableProperty] private string subjectName = string.Empty;
    [ObservableProperty] private int? selectedCreditHours;

    public SubjectViewModel(int? selectedCreditHours)
    {
        this.selectedCreditHours = selectedCreditHours;
    }

    [ObservableProperty] private string buttonText = "Add";
    [ObservableProperty] private bool isBusy;

    public int RequiredQuestionsForSelectedCreditHours => SelectedCreditHours switch
    {
        2 => 30,
        3 => 40,
        4 => 50,
        _ => 0
    };

    public string CreditHoursRuleText => SelectedCreditHours switch
    {
        2 => "2 Credit Hours = 30 Questions (showing 2-credit-hour subjects)",
        3 => "3 Credit Hours = 40 Questions (showing 3-credit-hour subjects)",
        4 => "4 Credit Hours = 50 Questions (showing 4-credit-hour subjects)",
        _ => "Select Credit Hours (2, 3, or 4) to filter subjects & quotas"
    };

    partial void OnSelectedCreditHoursChanged(int? value)
    {
        OnPropertyChanged(nameof(RequiredQuestionsForSelectedCreditHours));
        OnPropertyChanged(nameof(CreditHoursRuleText));
        ApplyCreditHourFilter();
    }

    private void ApplyCreditHourFilter()
    {
        Subjects.Clear();

        IEnumerable<SubjectModel> filtered = SelectedCreditHours.HasValue
            ? _allSubjects.Where(s => s.CreditHours == SelectedCreditHours.Value)
            : _allSubjects;

        foreach (var s in filtered)
            Subjects.Add(s);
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

            _allSubjects.Clear();
            _allSubjects.AddRange(await _db.GetSubjectsAsync());
            ApplyCreditHourFilter();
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
    private void EditSubject(SubjectModel item)
    {
        if (item == null) return;
        _editingSubjectId = item.SubjectId;
        SubjectCode = item.SubjectCode;
        SubjectName = item.SubjectName;
        SelectedCreditHours = CreditHourOptions.Contains(item.CreditHours) ? item.CreditHours : 3;

        ButtonText = "Update";
    }

    [RelayCommand]
    private void ResetSubject()
    {
        _editingSubjectId = null;
        SubjectCode = string.Empty;
        SubjectName = string.Empty;
        SelectedCreditHours = null;
        ButtonText = "Add";
    }

    [RelayCommand]
    private async Task SaveSubjectAsync()
    {
        if (string.IsNullOrWhiteSpace(SubjectCode) || string.IsNullOrWhiteSpace(SubjectName))
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Enter Subject Code and Subject Name.", "OK");
            return;
        }

        if (!SelectedCreditHours.HasValue || !CreditHourOptions.Contains(SelectedCreditHours.Value))
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Please select Credit Hours (2, 3, or 4).", "OK");
            return;
        }

        int creditHours = SelectedCreditHours.Value;
        int requiredQuestions = creditHours switch
        {
            2 => 30,
            3 => 40,
            4 => 50,
            _ => 0
        };

        try
        {
            if (_editingSubjectId.HasValue)
            {
                await _db.UpdateSubjectAsync(
                    _editingSubjectId.Value,
                    SubjectCode.Trim(),
                    SubjectName.Trim(),
                    creditHours);
            }
            else
            {
                await _db.InsertSubjectAsync(
                    SubjectCode.Trim(),
                    SubjectName.Trim(),
                    creditHours,
                    UserSession.CurrentUser?.Id);
            }

            await Shell.Current.DisplayAlertAsync(
                "Saved",
                $"Subject saved with {creditHours} credit hours ({requiredQuestions} questions required).",
                "OK");

            ResetSubject();
            await LoadDataAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Database Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task DeleteSubjectAsync(SubjectModel item)
    {
        if (item == null) return;
        bool confirm = await Shell.Current.DisplayAlertAsync("Delete Subject", $"Delete {item.SubjectName}?", "Yes", "Cancel");
        if (!confirm) return;

        try
        {
            await _db.DeleteSubjectAsync(item.SubjectId);
            _allSubjects.Remove(item);
            Subjects.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Cannot Delete", ex.Message, "OK");
        }
    }
}