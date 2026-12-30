using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class ManageSubjectsPage : ContentPage
{
    private readonly SubjectViewModel _vm;
    private bool _isLoading;

    public ManageSubjectsPage(SubjectViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_isLoading)
            return;

        try
        {
            _isLoading = true;
            await Dispatcher.DispatchAsync(async () => await _vm.LoadDataAsync());
        }
        finally
        {
            _isLoading = false;
        }
    }
}