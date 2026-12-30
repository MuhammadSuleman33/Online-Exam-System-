using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class ViewAddedQuestionPapersPage : ContentPage
{
    private readonly TeacherExaminationViewModel _vm;
    private bool _hasLoadedOnce;
    private bool _isLoading;

    public ViewAddedQuestionPapersPage(TeacherExaminationViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_isLoading || (_hasLoadedOnce && _vm.AddedPapers.Count > 0))
            return;

        try
        {
            _isLoading = true;
            await Dispatcher.DispatchAsync(async () =>
            {
                await _vm.LoadDataAsync();
                _hasLoadedOnce = true;
            });
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
        finally
        {
            _isLoading = false;
        }
    }
}