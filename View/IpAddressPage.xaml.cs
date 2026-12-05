using Online_Exam.ViewModel;

namespace Online_Exam.View;

public partial class IpAddressPage : ContentPage
{
    private readonly IpAddressViewModel _vm;

    public IpAddressPage(IpAddressViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await Task.Delay(100);
            await _vm.LoadIpAddressesAsync();
        });
    }
}