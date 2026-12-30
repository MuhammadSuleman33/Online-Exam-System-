using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Options;
using Online_Exam.Services;
using Online_Exam.View;

namespace Online_Exam.ViewModel;

[QueryProperty(nameof(SubjectName), "SubjectName")]
[QueryProperty(nameof(PaperAllocationId), "PaperAllocationId")]
[QueryProperty(nameof(TotalQuestions), "TotalQuestions")]
public partial class ExamSessionViewModel : ObservableObject
{
    private readonly Database _db;
    private readonly List<StudentQuestionDto> _questions = new();
    private IDispatcherTimer? _timer;
    private int _attemptId;
    private int _index;
    private int _questionSecondsLeft = 55;
    private int _totalSecondsLeft;
    private bool _initialized;
    private bool _finishing;

    public ExamSessionViewModel(Database db) => _db = db;

    [ObservableProperty] private string subjectName = "Exam Session";
    [ObservableProperty] private int paperAllocationId;
    [ObservableProperty] private int totalQuestions;

    [ObservableProperty] private string progressText = "Question 0 of 0";
    [ObservableProperty] private string currentQuestionText = string.Empty;
    [ObservableProperty] private string optionAText = string.Empty;
    [ObservableProperty] private string optionBText = string.Empty;
    [ObservableProperty] private string optionCText = string.Empty;
    [ObservableProperty] private string optionDText = string.Empty;

    [ObservableProperty] private bool isOptionA;
    [ObservableProperty] private bool isOptionB;
    [ObservableProperty] private bool isOptionC;
    [ObservableProperty] private bool isOptionD;

    [ObservableProperty] private string questionTimerText = "00:55";
    [ObservableProperty] private string totalTimerText = "00:00";
    [ObservableProperty] private string actionButtonText = "Next";

    private string? GetSelectedOption()
    {
        if (IsOptionA) return "A";
        if (IsOptionB) return "B";
        if (IsOptionC) return "C";
        if (IsOptionD) return "D";
        return null;
    }

    public async Task InitializeAsync(IDispatcher dispatcher)
    {
        if (_initialized || UserSession.CurrentStudent == null) return;
        _initialized = true;

        var loaded = await _db.GetShuffledQuestionsForStudentAsync(PaperAllocationId);
        _questions.Clear();
        _questions.AddRange(loaded);

        if (_questions.Count == 0)
        {
            await Shell.Current.DisplayAlert("No Questions", "No questions found for this paper.", "OK");
            await Shell.Current.GoToAsync("..");
            return;
        }

        int qCount = _questions.Count;
        TotalQuestions = qCount;
        _attemptId = await _db.StartStudentExamAttemptAsync(
            UserSession.CurrentStudent.StudentId, PaperAllocationId, qCount);

        _totalSecondsLeft = (qCount + 5) * 60;
        LoadQuestion(0);

        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += async (_, _) => await TickAsync();
        _timer.Start();
    }

    public void StopTimers()
    {
        if (_timer != null)
        {
            _timer.Stop();
            _timer = null;
        }
    }

    private void LoadQuestion(int index)
    {
        _index = index;
        var q = _questions[index];

        ProgressText = $"Question {index + 1} of {_questions.Count}";
        CurrentQuestionText = q.QuestionText;
        OptionAText = $"A. {q.OptionA}";
        OptionBText = $"B. {q.OptionB}";
        OptionCText = $"C. {q.OptionC}";
        OptionDText = $"D. {q.OptionD}";

        IsOptionA = IsOptionB = IsOptionC = IsOptionD = false;
        _questionSecondsLeft = 55;
        QuestionTimerText = "00:55";
        ActionButtonText = (index == _questions.Count - 1) ? "Finish" : "Next";
    }

    private async Task TickAsync()
    {
        if (_finishing) return;

        _totalSecondsLeft = Math.Max(0, _totalSecondsLeft - 1);
        TotalTimerText = $"{_totalSecondsLeft / 60:00}:{_totalSecondsLeft % 60:00}";

        if (_totalSecondsLeft <= 0)
        {
            await SaveCurrentAsync(isTimedOut: true);
            await FinishExamAsync();
            return;
        }

        _questionSecondsLeft = Math.Max(0, _questionSecondsLeft - 1);
        QuestionTimerText = $"{_questionSecondsLeft / 60:00}:{_questionSecondsLeft % 60:00}";

        if (_questionSecondsLeft <= 0)
        {
            await SaveCurrentAsync(isTimedOut: true);
            if (_index < _questions.Count - 1)
                LoadQuestion(_index + 1);
            else
                await FinishExamAsync();
        }
    }

    private async Task SaveCurrentAsync(bool isTimedOut)
    {
        if (_attemptId <= 0 || _index < 0 || _index >= _questions.Count) return;
        var q = _questions[_index];
        var selected = isTimedOut ? null : GetSelectedOption();
        await _db.SaveStudentQuestionAnswerAsync(_attemptId, q.QuestionId, selected, isTimedOut && selected == null);
    }

    [RelayCommand]
    private async Task NextOrFinishAsync()
    {
        if (_finishing) return;
        await SaveCurrentAsync(isTimedOut: false);

        if (_index < _questions.Count - 1)
            LoadQuestion(_index + 1);
        else
            await FinishExamAsync();
    }

    private async Task FinishExamAsync()
    {
        if (_finishing) return;
        _finishing = true;
        StopTimers();

        var summary = await _db.SubmitAndGradeExamAsync(_attemptId, _questions.Count);
        await Shell.Current.GoToAsync(nameof(ExamResultPage), new Dictionary<string, object>
        {
            ["SubjectName"] = SubjectName,
            ["AttemptId"] = _attemptId,
            ["Score"] = summary.Score,
            ["TotalQuestions"] = summary.TotalQuestions
        });
    }
}