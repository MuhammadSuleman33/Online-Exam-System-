using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;

namespace Online_Exam.ViewModel;

public partial class ViewQuestionPaperViewModel : BaseRoleViewModel
{
    private readonly Database _db;
    private EditableQuestionModel? _currentQuestion;

    public ViewQuestionPaperViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<EditableQuestionModel> Questions { get; } = new();
    public List<string> AnswerChoices { get; } = new() { "A", "B", "C", "D" };

    [ObservableProperty] private string paperTitle = "View Question Paper";
    [ObservableProperty] private bool isEditVisible;
    [ObservableProperty] private string questionText = string.Empty;
    [ObservableProperty] private string optionA = string.Empty;
    [ObservableProperty] private string optionB = string.Empty;
    [ObservableProperty] private string optionC = string.Empty;
    [ObservableProperty] private string optionD = string.Empty;
    [ObservableProperty] private string answer = "A";
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    public async Task LoadQuestionsAsync()
    {
        if (IsBusy) return;
        SyncRoleState();
        if (!await EnsureRoleAsync(2)) return;

        var paper = UserSession.SelectedTeacherPaper;
        if (paper == null) return;

        try
        {
            IsBusy = true;
            PaperTitle = $"{paper.SubjectName} ({paper.ExamCode}) — {paper.DegreeName} Sem {paper.SemesterNo} [{paper.GroupName}]";
            Questions.Clear();
            foreach (var q in await _db.GetPaperQuestionsForEditAsync(paper.PaperId))
                Questions.Add(q);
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
    private void UpdateQuestion(EditableQuestionModel? item)
    {
        if (item == null) return;
        _currentQuestion = item;
        QuestionText = item.QuestionText;
        OptionA = item.OptionA;
        OptionB = item.OptionB;
        OptionC = item.OptionC;
        OptionD = item.OptionD;
        Answer = string.IsNullOrWhiteSpace(item.CorrectOption) ? "A" : item.CorrectOption.ToUpper();
        IsEditVisible = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        _currentQuestion = null;
        IsEditVisible = false;
    }

    [RelayCommand]
    private async Task SubmitEditAsync()
    {
        if (_currentQuestion == null) return;
        if (string.IsNullOrWhiteSpace(QuestionText) ||
            string.IsNullOrWhiteSpace(OptionA) ||
            string.IsNullOrWhiteSpace(OptionB) ||
            string.IsNullOrWhiteSpace(OptionC) ||
            string.IsNullOrWhiteSpace(OptionD))
        {
            await Shell.Current.DisplayAlert("Validation", "Question and Options A–D are required.", "OK");
            return;
        }

        try
        {
            await _db.UpdatePaperQuestionAsync(
                _currentQuestion.QuestionId,
                _currentQuestion.PaperId,
                QuestionText.Trim(),
                OptionA.Trim(),
                OptionB.Trim(),
                OptionC.Trim(),
                OptionD.Trim(),
                Answer);

            IsEditVisible = false;
            _currentQuestion = null;
            await LoadQuestionsAsync();
            await Shell.Current.DisplayAlert("Success", "Question updated.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }
}