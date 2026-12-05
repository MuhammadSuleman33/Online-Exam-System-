using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class ExamCodeViewModel : BaseRoleViewModel
{
    private readonly Database _db;
    private int? _editingExamId;

    public ExamCodeViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<ExamModel> Exams { get; } = new();

    [ObservableProperty] private string newExamCode = string.Empty;
    [ObservableProperty] private string newExamName = string.Empty;
    [ObservableProperty] private string examButtonText = "Add";
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    public async Task LoadExamsAsync()
    {
        if (IsBusy) return;
        SyncRoleState();
        if (!await EnsureRoleAsync(1)) return;

        try
        {
            IsBusy = true;
            Exams.Clear();
            foreach (var e in await _db.GetAllExamsAsync())
                Exams.Add(e);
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
    private void EditExam(ExamModel item)
    {
        if (item == null) return;
        _editingExamId = item.ExamId;
        NewExamCode = item.ExamCode;
        NewExamName = item.ExamName ?? string.Empty;
        ExamButtonText = "Update";
    }

    [RelayCommand]
    private void ResetExam()
    {
        _editingExamId = null;
        NewExamCode = string.Empty;
        NewExamName = string.Empty;
        ExamButtonText = "Add";
    }

    [RelayCommand]
    private async Task AddExamAsync()
    {
        if (string.IsNullOrWhiteSpace(NewExamCode))
        {
            await Shell.Current.DisplayAlert("Validation", "Please enter an Exam Code.", "OK");
            return;
        }

        try
        {
            string? examName = string.IsNullOrWhiteSpace(NewExamName) ? null : NewExamName.Trim();
            if (_editingExamId.HasValue)
            {
                await _db.UpdateExamAsync(_editingExamId.Value, NewExamCode.Trim(), examName);
            }
            else
            {
                await _db.InsertExamAsync(NewExamCode.Trim(), examName, UserSession.CurrentUser?.Id);
            }

            ResetExam();
            await LoadExamsAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Database Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task DeleteExamAsync(ExamModel item)
    {
        if (item == null) return;
        bool confirm = await Shell.Current.DisplayAlert("Delete Exam Code", $"Delete {item.ExamCode}?", "Yes", "Cancel");
        if (!confirm) return;

        try
        {
            await _db.DeleteExamAsync(item.ExamId);
            Exams.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Cannot Delete", ex.Message, "OK");
        }
    }
}