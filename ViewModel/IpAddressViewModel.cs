using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Online_Exam.Models;
using Online_Exam.Services;
using System.Collections.ObjectModel;

namespace Online_Exam.ViewModel;

public partial class IpAddressViewModel : BaseRoleViewModel
{
    private readonly Database _db;
    private int? _editingIpId;

    public IpAddressViewModel(Database db)
    {
        _db = db;
    }

    public ObservableCollection<IpAddressModel> IpAddresses { get; } = new();

    [ObservableProperty] private string newIpAddress = string.Empty;
    [ObservableProperty] private string ipButtonText = "Add";
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    public async Task LoadIpAddressesAsync()
    {
        if (IsBusy) return;
        SyncRoleState();
        if (!await EnsureRoleAsync(1)) return;

        try
        {
            IsBusy = true;
            IpAddresses.Clear();
            foreach (var ip in await _db.GetAllIpAddressesAsync())
                IpAddresses.Add(ip);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void EditIp(IpAddressModel item)
    {
        if (item == null) return;
        _editingIpId = item.IpId;
        NewIpAddress = item.IpAddress;
        IpButtonText = "Update";
    }

    [RelayCommand]
    private void ResetIp()
    {
        _editingIpId = null;
        NewIpAddress = string.Empty;
        IpButtonText = "Add";
    }

    [RelayCommand]
    private async Task AddIpAsync()
    {
        if (string.IsNullOrWhiteSpace(NewIpAddress))
        {
            await Shell.Current.DisplayAlert("Validation", "Please enter an IP Address.", "OK");
            return;
        }

        try
        {
            if (_editingIpId.HasValue)
            {
                await _db.UpdateIpAddressAsync(_editingIpId.Value, NewIpAddress.Trim());
            }
            else
            {
                await _db.InsertIpAddressAsync(NewIpAddress.Trim(), UserSession.CurrentUser?.Id);
            }

            ResetIp();
            await LoadIpAddressesAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Database Error", ex.Message, "OK");
        }
    }

    [RelayCommand]
    private async Task DeleteIpAsync(IpAddressModel item)
    {
        if (item == null) return;
        bool confirm = await Shell.Current.DisplayAlert("Delete IP Address", $"Delete {item.IpAddress}?", "Yes", "Cancel");
        if (!confirm) return;

        try
        {
            await _db.DeleteIpAddressAsync(item.IpId);
            IpAddresses.Remove(item);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Cannot Delete", ex.Message, "OK");
        }
    }
}