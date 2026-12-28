using System;
using System.Windows;
using System.Windows.Controls;

namespace Flow.Launcher.Plugin.MonitorManager;

public sealed class PetSettings
{
    public string? ProtectedProcesses { get; set; }
    public string[]? LeftMenu { get; set; }
    public bool Enabled { get; set; } = true;
    public int? X { get; set; }
    public int? Y { get; set; }
}

public sealed partial class Main
{
    private PetSettings petSettings = new();
    private PetWindow? pet;
    private ProtectionWindow? protectionWindow;
    private MenuLayoutWindow? layoutWindow;
    private event Action? ProtectionChanged;
    private bool disposed;

    private void InitPet()
    {
        try
        {
            petSettings = api!.LoadSettingJsonStorage<PetSettings>();
            bool migrate = petSettings.ProtectedProcesses == null;
            petSettings.ProtectedProcesses ??= MoveProtection.Default;
            if (windows is WindowsDesktop native) native.SetProtectedProcesses(petSettings.ProtectedProcesses);
            if (migrate) SavePet();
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
                () => SavePet(), () => EnablePet(false));
            pet.ManageProtection += ManageProtection;
            pet.CustomizeMenu += CustomizeMenu;
            pet.Show();
        }
        catch (Exception ex)
        {
            pet?.Close();
            pet = null;
            api?.LogError(nameof(PetWindow), ex.ToString());
        }
    }

    private void CustomizeMenu()
    {
        if (pet == null) return;
        if (layoutWindow != null)
        {
            layoutWindow.WindowState = WindowState.Normal;
            layoutWindow.Activate();
            return;
        }
        layoutWindow = new MenuLayoutWindow(petSettings.LeftMenu, ids =>
        {
            var previous = petSettings.LeftMenu;
            petSettings.LeftMenu = ids;
            if (SavePet())
            {
                pet?.Collapse();
                return true;
            }
            petSettings.LeftMenu = previous;
            return false;
        }, windows.Monitors()) { Owner = pet };
        layoutWindow.Closed += (_, _) => layoutWindow = null;
        layoutWindow.Show();
    }

    private void ManageProtection()
    {
        if (pet == null) return;
        if (protectionWindow != null)
        {
            protectionWindow.WindowState = WindowState.Normal;
            protectionWindow.Activate();
            return;
        }
        protectionWindow = new ProtectionWindow(petSettings.ProtectedProcesses, SaveProtection) { Owner = pet };
        protectionWindow.Closed += (_, _) => protectionWindow = null;
        protectionWindow.Show();
    }

    private bool SaveProtection(string value)
    {
        var previous = petSettings.ProtectedProcesses;
        petSettings.ProtectedProcesses = value;
        if (!SavePet())
        {
            petSettings.ProtectedProcesses = previous;
            return false;
        }
        if (windows is WindowsDesktop native) native.SetProtectedProcesses(value);
        ProtectionChanged?.Invoke();
        return true;
    }

    private bool SavePet()
    {
        try
        {
            api?.SaveSettingJsonStorage<PetSettings>();
            return true;
        }
        catch (Exception ex)
        {
            api?.LogError(nameof(PetSettings), ex.ToString());
            return false;
        }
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
        var heading = new TextBlock
        {
            Text = Text("窗口移动保护名单", "Protected processes"),
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 20, 0, 4)
        };
        var hint = new TextBlock
        {
            Text = Text("每行一个进程名，例如 exefile.exe。名单中的窗口仍可收起和恢复，但不会被插件移动、交换或找回。",
                "One process name per line, e.g. exefile.exe. Protected windows can be hidden and restored but never moved, swapped or rescued."),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
        };
        var names = new TextBox
        {
            Text = petSettings.ProtectedProcesses ?? MoveProtection.Default, AcceptsReturn = true,
            MinHeight = 80, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var apply = new Button
        {
            Content = Text("保存保护名单", "Save protected processes"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0)
        };
        void SyncNames() => names.Text = petSettings.ProtectedProcesses ?? MoveProtection.Default;
        names.Loaded += (_, _) =>
        {
            SyncNames();
            ProtectionChanged += SyncNames;
        };
        names.Unloaded += (_, _) => ProtectionChanged -= SyncNames;
        names.TextChanged += (_, _) => apply.Content = Text("保存保护名单", "Save protected processes");
        apply.Click += (_, _) =>
        {
            if (SaveProtection(names.Text))
            {
                protectionWindow?.Close();
                apply.Content = Text("已保存", "Saved");
            }
            else apply.Content = Text("保存失败，请重试", "Save failed, retry");
        };
        return new UserControl { Content = new StackPanel { Children = { toggle, reset, heading, hint, names, apply } } };
    }
}
