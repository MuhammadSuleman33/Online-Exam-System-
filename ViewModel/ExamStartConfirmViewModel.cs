using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.View;

namespace Online_Exam.ViewModel;

[QueryProperty(nameof(DegreeName), "DegreeName")]
[QueryProperty(nameof(SubjectName), "SubjectName")]
[QueryProperty(nameof(GroupName), "GroupName")]
[QueryProperty(nameof(SemesterNo), "SemesterNo")]
[QueryProperty(nameof(TeacherName), "TeacherName")]
[QueryProperty(nameof(PaperAllocationId), "PaperAllocationId")]
[QueryProperty(nameof(TotalQuestions), "TotalQuestions")]
[QueryProperty(nameof(ScheduledStartDateTime), "ScheduledStartDateTime")]
public partial class ExamStartConfirmViewModel : ObservableObject
{
    private IDispatcherTimer? _timer;
    private bool _navigated;

    [ObservableProperty] private string degreeName = string.Empty;
    [ObservableProperty] private string subjectName = string.Empty;
    [ObservableProperty] private string groupName = "General";
    [ObservableProperty] private byte semesterNo;
    [ObservableProperty] private string teacherName = "Assigned Faculty";
    [ObservableProperty] private int paperAllocationId;
    [ObservableProperty] private int totalQuestions;
    [ObservableProperty] private DateTime scheduledStartDateTime = DateTime.Now;

    [ObservableProperty] private string gateStatusText = "Checking schedule...";
    [ObservableProperty] private string countdownText = "10:00";
    [ObservableProperty] private bool canEnterExam;

    public void StartGateTimer(IDispatcher dispatcher)
    {
        StopGateTimer();
        _navigated = false;
        Tick();

        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    public void StopGateTimer()
    {
        if (_timer != null)
        {
            _timer.Stop();
            _timer = null;
        }
    }

    private void Tick()
    {
        var remaining = ScheduledStartDateTime - DateTime.Now;

        if (remaining <= TimeSpan.Zero)
        {
            CountdownText = "00:00";
            GateStatusText = "Exam window is open.";
            CanEnterExam = true;
            StopGateTimer();

            if (!_navigated)
            {
                _navigated = true;
                _ = EnterExamAsync();
            }
            return;
        }

        if (remaining <= TimeSpan.FromMinutes(10))
        {
            GateStatusText = "Pre-exam gate active (starts in <= 10 min)";
            CountdownText = $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";
            CanEnterExam = false;
        }
        else
        {
            GateStatusText = $"Scheduled for {ScheduledStartDateTime:g}";
            CountdownText = "WAITING";
            CanEnterExam = false;
        }
    }

    [RelayCommand]
    private async Task EnterExamAsync()
    {
        StopGateTimer();
        await Shell.Current.GoToAsync(nameof(ExamSessionPage), new Dictionary<string, object>
        {
            ["SubjectName"] = SubjectName,
            ["PaperAllocationId"] = PaperAllocationId,
            ["TotalQuestions"] = TotalQuestions
        });
    }
}