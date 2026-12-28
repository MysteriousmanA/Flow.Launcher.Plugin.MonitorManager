using System;
using System.Windows;
using System.Windows.Controls;

namespace Flow.Launcher.Plugin.MonitorManager;

public sealed class PetSettings
{
    public bool Enabled { get; set; } = true;
    public int? X { get; set; }
    public int? Y { get; set; }
}

public sealed partial class Main
{
    private PetSettings petSettings = new();
    private PetWindow? pet;
    private bool disposed;

    private void InitPet()
    {
        try
        {
            petSettings = api!.LoadSettingJsonStorage<PetSettings>();
            Application.Current?.Dispatcher.InvokeAsync(UpdatePet);
        }
        catch (Exception ex) { api?.LogError(nameof(PetWindow), ex.ToString()); }
    }

    private void UpdatePet()
    {
        if (disposed) return;
        try
        {
            if (!petSettings.Enabled)
            {
                pet?.Close();
                pet = null;
                return;
            }
            if (pet != null) return;
            pet = new PetWindow(petSettings, windows, desktop.HasSession,
                (cmd, target, source, active) => RunAsync(cmd, target, source, active),
                SavePet, () => EnablePet(false));
            pet.Show();
        }
        catch (Exception ex)
        {
            pet?.Close();
            pet = null;
            api?.LogError(nameof(PetWindow), ex.ToString());
        }
    }

    private void SavePet()
    {
        try { api?.SaveSettingJsonStorage<PetSettings>(); }
        catch (Exception ex) { api?.LogError(nameof(PetSettings), ex.ToString()); }
    }

    private void EnablePet(bool enabled)
    {
        petSettings.Enabled = enabled;
        UpdatePet();
        SavePet();
    }

    private void DisposePet() => Application.Current?.Dispatcher.InvokeAsync(() =>
    {
        disposed = true;
        pet?.Close();
        pet = null;
    });

    public Control CreateSettingPanel()
    {
        var toggle = new CheckBox
        {
            Content = Text("显示像素猫快捷菜单", "Show pixel cat shortcut menu"),
            IsChecked = petSettings.Enabled
        };
        toggle.Loaded += (_, _) => toggle.IsChecked = petSettings.Enabled;
        toggle.Click += (_, _) => EnablePet(toggle.IsChecked == true);
        var reset = new Button
        {
            Content = Text("移回主屏右下角", "Return to primary display"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0)
        };
        reset.Click += (_, _) =>
        {
            petSettings.X = petSettings.Y = null;
            toggle.IsChecked = true;
            EnablePet(true);
            pet?.Home();
        };
        return new UserControl { Content = new StackPanel { Children = { toggle, reset } } };
    }
}
