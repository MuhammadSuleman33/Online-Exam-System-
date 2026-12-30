using Online_Exam.Models;
using Online_Exam.Services;

namespace Online_Exam.View;

public partial class TryRunSessionPage : ContentPage
{
    private readonly Database _db;
    private readonly List<EditableQuestionModel> _questions = new();
    private readonly Dictionary<int, string> _selectedAnswers = new();

    private int? _loadedPaperId;
    private int _currentIndex;
    private bool _isSyncingRadioButtons;

    public TryRunSessionPage(Database db)
    {
        InitializeComponent();
        _db = db;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            var paper = UserSession.SelectedTryRunPaper;
            if (paper == null || paper.PaperId <= 0)
            {
                HeaderLabel.Text = "No allocated Try Run paper selected.";
                ProgressLabel.Text = "0 / 0";
                QuestionHeaderLabel.Text = string.Empty;
                NextOrFinishButton.IsEnabled = false;
                return;
            }

            if (_loadedPaperId == paper.PaperId && _questions.Count > 0)
                return;

            HeaderLabel.Text = $"Try Run: {paper.SubjectName} ({paper.ExamCode}) — {paper.DegreeName} Sem {paper.SemesterNo}";
            ProgressLabel.Text = "Loading...";
            NextOrFinishButton.IsEnabled = false;

            try
            {
                var loaded = await _db.StartTryRunPaperAsync(paper.PaperId, paper.TryRunPassword);
                _loadedPaperId = paper.PaperId;
                _questions.Clear();
                _selectedAnswers.Clear();
                _questions.AddRange(loaded);
                _currentIndex = 0;

                if (_questions.Count == 0)
                {
                    ProgressLabel.Text = "0 / 0";
                    QuestionHeaderLabel.Text = "No questions found for this paper.";
                    return;
                }

                RenderCurrentQuestion();
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync("Try Run Error", ex.Message, "OK");
            }
        });
    }

    private void RenderCurrentQuestion()
    {
        if (_questions.Count == 0)
            return;

        var q = _questions[_currentIndex];
        int srNo = q.SrNo > 0 ? q.SrNo : _currentIndex + 1;

        ProgressLabel.Text = $"{_currentIndex + 1} / {_questions.Count}";
        QuestionHeaderLabel.Text = $"{srNo}. {q.QuestionText}";

        OptionALabel.Text = $"A) {q.OptionA}";
        OptionBLabel.Text = $"B) {q.OptionB}";
        OptionCLabel.Text = $"C) {q.OptionC}";
        OptionDLabel.Text = $"D) {q.OptionD}";

        _selectedAnswers.TryGetValue(_currentIndex, out string? savedAnswer);
        SetRadioSelection(savedAnswer);

        bool isLast = _currentIndex >= _questions.Count - 1;
        NextOrFinishButton.Text = isLast ? "Finish" : "Next";
        NextOrFinishButton.BackgroundColor = isLast ? Color.FromArgb("#0F766E") : Color.FromArgb("#2563EB");
        NextOrFinishButton.IsEnabled = true;
    }

    private void SetRadioSelection(string? answer)
    {
        _isSyncingRadioButtons = true;
        try
        {
            OptionARadio.IsChecked = answer == "A";
            OptionBRadio.IsChecked = answer == "B";
            OptionCRadio.IsChecked = answer == "C";
            OptionDRadio.IsChecked = answer == "D";
        }
        finally
        {
            _isSyncingRadioButtons = false;
        }
    }

    private void OptionRadio_CheckedChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (_isSyncingRadioButtons || !e.Value || sender is not RadioButton rb)
            return;

        if (rb.Value is string choice)
            _selectedAnswers[_currentIndex] = choice;
    }

    private async void OnNextOrFinishClicked(object? sender, EventArgs e)
    {
        if (_questions.Count == 0)
            return;

        if (_currentIndex < _questions.Count - 1)
        {
            _currentIndex++;
            RenderCurrentQuestion();
            return;
        }

        await Shell.Current.DisplayAlertAsync(
            "Try Run Completed",
            $"Reviewed {_questions.Count} question(s) ({_selectedAnswers.Count} answered).",
            "OK");

        await Shell.Current.GoToAsync("..");
    }
}