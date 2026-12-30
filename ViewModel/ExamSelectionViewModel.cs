using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using Online_Exam.View;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class ExamSelectionViewModel : ObservableObject
{
    private readonly Database _db;

    public ExamSelectionViewModel(Database db) => _db = db;

    [ObservableProperty] private bool isBusy;
    public ObservableCollection<StudentEnrolledExamItem> Exams { get; } = new();

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy || UserSession.CurrentStudent == null) return;
        try
        {
            IsBusy = true;
            var st = UserSession.CurrentStudent;
            var items = await _db.GetStudentEnrolledExamsAsync(st.StudentId);
            Exams.Clear();
            foreach (var item in items.Where(e => e.SemesterId <= 0 || e.SemesterId == st.SemesterId))
                Exams.Add(item);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ProceedAsync(StudentEnrolledExamItem? item)
    {
        if (item == null || UserSession.CurrentStudent == null) return;
        if (item.AlreadyAttempted)
        {
            await Shell.Current.DisplayAlert("Already Submitted", "You have already attempted this exam.", "OK");
            return;
        }

        var st = UserSession.CurrentStudent;
        await Shell.Current.GoToAsync(nameof(ExamStartConfirmPage), new Dictionary<string, object>
        {
            ["DegreeName"] = st.DegreeName ?? string.Empty,
            ["SubjectName"] = item.SubjectName,
            ["GroupName"] = "General",
            ["SemesterNo"] = st.SemesterNo,
            ["TeacherName"] = "Assigned Faculty",
            ["PaperAllocationId"] = item.PaperAllocationId,
            ["TotalQuestions"] = item.TotalQuestions,
            ["ScheduledStartDateTime"] = item.ScheduledStartDateTime ?? DateTime.Now
        });
    }
}