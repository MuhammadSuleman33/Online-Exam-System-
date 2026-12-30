using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

[QueryProperty(nameof(PaperId), "paperId")]
public partial class AddQuestionEntryViewModel : BaseRoleViewModel
{
    private readonly Database _db;

    public AddQuestionEntryViewModel(Database db)
    {
        _db = db;
    }

    [ObservableProperty] private int paperId;
    [ObservableProperty] private string paperTitle = UserSession.ActiveQuestionPaperTitle;
    [ObservableProperty] private int creditHours = UserSession.ActiveQuestionPaperCreditHours;
    [ObservableProperty] private int questionNumber = 1;
    [ObservableProperty] private bool isSaving;

    [ObservableProperty] private string questionText = string.Empty;
    [ObservableProperty] private string optionA = string.Empty;
    [ObservableProperty] private string optionB = string.Empty;
    [ObservableProperty] private string optionC = string.Empty;
    [ObservableProperty] private string optionD = string.Empty;
    [ObservableProperty] private string correctOption = "A";

    public List<string> AnswerOptions { get; } = ["A", "B", "C", "D"];
    public ObservableCollection<EditableQuestionModel> SavedQuestions { get; } = new();

    public int RequiredQuestions => CreditHours switch
    {
        2 => 30,
        3 => 40,
        4 => 50,
        _ => 0
    };

    public string QuotaSummary => RequiredQuestions > 0
        ? $"Credit Hours: {CreditHours} • Target: {SavedQuestions.Count} / {RequiredQuestions} MCQs"
        : $"Saved: {SavedQuestions.Count} MCQs";

    partial void OnPaperIdChanged(int value)
    {
        if (value > 0)
            UserSession.ActiveQuestionPaperId = value;
    }

    partial void OnCreditHoursChanged(int value)
    {
        OnPropertyChanged(nameof(RequiredQuestions));
        OnPropertyChanged(nameof(QuotaSummary));
    }

    [RelayCommand]
    public async Task LoadPaperAsync()
    {
        int sessionPaperId = UserSession.ActiveQuestionPaperId ?? 0;
        int resolvedPaperId = PaperId > 0 ? PaperId : sessionPaperId;

        if (resolvedPaperId <= 0) return;

        PaperId = resolvedPaperId;
        PaperTitle = UserSession.ActiveQuestionPaperTitle;
        CreditHours = UserSession.ActiveQuestionPaperCreditHours;

        var existing = await _db.GetPaperQuestionsAsync(PaperId);
        SavedQuestions.Clear();
        int index = 1;

        if (existing != null)
        {
            foreach (var q in existing)
            {
                SavedQuestions.Add(new EditableQuestionModel
                {
                    SrNo = q.SrNo > 0 ? q.SrNo : index++,
                    QuestionId = q.QuestionId,
                    PaperId = q.PaperId > 0 ? q.PaperId : resolvedPaperId,
                    QuestionText = q.QuestionText,
                    OptionA = q.OptionA,
                    OptionB = q.OptionB,
                    OptionC = q.OptionC,
                    OptionD = q.OptionD,
                    CorrectOption = string.IsNullOrWhiteSpace(q.CorrectOption) ? "A" : q.CorrectOption
                });
            }
        }

        QuestionNumber = SavedQuestions.Count + 1;
        OnPropertyChanged(nameof(QuotaSummary));
    }

    [RelayCommand]
    private async Task NextQuestionAsync()
    {
        if (IsSaving) return;

        int sessionPaperId = UserSession.ActiveQuestionPaperId ?? 0;
        int resolvedPaperId = PaperId > 0 ? PaperId : sessionPaperId;
        if (resolvedPaperId <= 0)
        {
            await Shell.Current.DisplayAlertAsync("Error", "No active question paper was found.", "OK");
            return;
        }

        if (RequiredQuestions > 0 && SavedQuestions.Count >= RequiredQuestions)
        {
            await Shell.Current.DisplayAlertAsync(
                "Too Many Questions",
                $"Too many questions. A {CreditHours}-credit-hour subject allows at most {RequiredQuestions} questions.",
                "OK");
            return;
        }

        if (string.IsNullOrWhiteSpace(QuestionText) ||
            string.IsNullOrWhiteSpace(OptionA) ||
            string.IsNullOrWhiteSpace(OptionB) ||
            string.IsNullOrWhiteSpace(OptionC) ||
            string.IsNullOrWhiteSpace(OptionD))
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Please enter the question and all four options (A, B, C, D).", "OK");
            return;
        }

        string normalizedAnswer = (CorrectOption ?? "A").Trim().ToUpperInvariant();
        if (normalizedAnswer is not ("A" or "B" or "C" or "D"))
        {
            await Shell.Current.DisplayAlertAsync("Validation", "Correct answer must be A, B, C, or D.", "OK");
            return;
        }

        try
        {
            IsSaving = true;

            await _db.AddPaperQuestionAsync(
                resolvedPaperId,
                QuestionNumber,
                QuestionText.Trim(),
                OptionA.Trim(),
                OptionB.Trim(),
                OptionC.Trim(),
                OptionD.Trim(),
                normalizedAnswer);

            SavedQuestions.Add(new EditableQuestionModel
            {
                SrNo = QuestionNumber,
                PaperId = resolvedPaperId,
                QuestionText = QuestionText.Trim(),
                OptionA = OptionA.Trim(),
                OptionB = OptionB.Trim(),
                OptionC = OptionC.Trim(),
                OptionD = OptionD.Trim(),
                CorrectOption = normalizedAnswer
            });

            QuestionNumber++;
            QuestionText = string.Empty;
            OptionA = string.Empty;
            OptionB = string.Empty;
            OptionC = string.Empty;
            OptionD = string.Empty;
            CorrectOption = "A";
            OnPropertyChanged(nameof(QuotaSummary));
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Save Error", ex.Message, "OK");
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task FinishPaperAsync()
    {
        int actualCount = SavedQuestions.Count;

        if (RequiredQuestions > 0)
        {
            if (actualCount > RequiredQuestions)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Too Many Questions",
                    $"Too many questions ({actualCount}). A {CreditHours}-credit-hour subject requires exactly {RequiredQuestions} questions.",
                    "OK");
                return;
            }

            if (actualCount < RequiredQuestions)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Not Enough Questions",
                    $"Not enough questions ({actualCount}). A {CreditHours}-credit-hour subject requires exactly {RequiredQuestions} questions.",
                    "OK");
                return;
            }
        }

        await Shell.Current.GoToAsync("..");
    }
}