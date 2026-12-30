using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Google.Android.Material.Color.Utilities;
using Online_Exam.View;

namespace Online_Exam.ViewModel;

[QueryProperty(nameof(SubjectName), "SubjectName")]
[QueryProperty(nameof(AttemptId), "AttemptId")]
[QueryProperty(nameof(Score), "Score")]
[QueryProperty(nameof(TotalQuestions), "TotalQuestions")]
public partial class ExamResultViewModel : ObservableObject
{
    [ObservableProperty] private string subjectName = "Exam";
    [ObservableProperty] private int attemptId;
    [ObservableProperty] private int score;
    [ObservableProperty] private int totalQuestions;

    public string ScoreSummary => $"{Score} / {TotalQuestions}";
    public string PercentageText => TotalQuestions > 0
        ? $"Percentage: {(double)Score / TotalQuestions * 100:0.0}%"
        : "Percentage: 0.0%";

    partial void OnScoreChanged(int value) => OnPropertyChanged(nameof(ScoreSummary));
    partial void OnTotalQuestionsChanged(int value)
    {
        OnPropertyChanged(nameof(ScoreSummary));
        OnPropertyChanged(nameof(PercentageText));
    }

    [RelayCommand]
    private Task ReturnToDashboardAsync() => Shell.Current.GoToAsync($"//{nameof(DynamicDashboardPage)}");
}