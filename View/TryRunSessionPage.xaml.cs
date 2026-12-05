using Online_Exam.Models;
using Online_Exam.Services;

namespace Online_Exam.View;

public partial class TryRunSessionPage : ContentPage
{
    private readonly Database _db;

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
            if (paper == null) return;

            HeaderLabel.Text = $"Try Run: {paper.SubjectName} ({paper.ExamCode}) — {paper.DegreeName} Sem {paper.SemesterNo}";
            QuestionsContainer.Children.Clear();

            var questions = await _db.StartTryRunPaperAsync(paper.PaperId, paper.TryRunPassword);
            foreach (var q in questions)
            {
                var card = new Border
                {
                    Padding = 12,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                    BackgroundColor = Colors.WhiteSmoke
                };
                var stack = new VerticalStackLayout { Spacing = 4 };
                stack.Children.Add(new Label { Text = $"{q.SrNo}. {q.QuestionText}", FontAttributes = FontAttributes.Bold });
                stack.Children.Add(new Label { Text = $"A) {q.OptionA}" });
                stack.Children.Add(new Label { Text = $"B) {q.OptionB}" });
                stack.Children.Add(new Label { Text = $"C) {q.OptionC}" });
                stack.Children.Add(new Label { Text = $"D) {q.OptionD}" });
                stack.Children.Add(new Label { Text = $"Answer Key: {q.CorrectOption}", TextColor = Colors.DarkGreen, FontAttributes = FontAttributes.Bold });
                card.Content = stack;
                QuestionsContainer.Children.Add(card);
            }
        });
    }
}