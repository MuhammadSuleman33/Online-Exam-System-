using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class AddStudentAttendancePage : ContentPage
{
    private readonly TeacherExaminationViewModel _vm;
    private bool _hasLoadedOnce;

    public AddStudentAttendancePage(TeacherExaminationViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_hasLoadedOnce && _vm.Degrees.Count > 0)
            return;

        _hasLoadedOnce = true;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await Task.Delay(100);
            await _vm.LoadDataAsync();
        });
    }
}