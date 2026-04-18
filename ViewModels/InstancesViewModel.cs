using System.Collections.ObjectModel;
using System.IO;
using NexusLauncher.Core;
using NexusLauncher.Modules;

namespace NexusLauncher.ViewModels;

public class InstancesViewModel : ViewModelBase
{
    private MinecraftInstance? _selectedInstance;
    private ObservableCollection<ModInfo> _mods = new();
    private bool _showMods;

    public MinecraftInstance? SelectedInstance
    {
        get => _selectedInstance;
        set
        {
            SetProperty(ref _selectedInstance, value);
            LoadMods();
        }
    }

    public ObservableCollection<MinecraftInstance> Instances { get; }

    public ObservableCollection<ModInfo> Mods
    {
        get => _mods;
        set => SetProperty(ref _mods, value);
    }

    public bool ShowMods
    {
        get => _showMods;
        set => SetProperty(ref _showMods, value);
    }

    public InstancesViewModel(ObservableCollection<MinecraftInstance> instances)
    {
        Instances = instances;
    }

    public void RefreshInstances()
    {
        InstanceManager.Refresh();
        Instances.Clear();
        foreach (var inst in InstanceManager.GetAll().OrderByDescending(i => i.LastPlayed))
            Instances.Add(inst);
    }

    public async Task DeleteInstanceAsync(MinecraftInstance instance)
    {
        // 显示删除中提示
        NotificationService.Show($"正在删除实例: {instance.Name}...", HintType.Info);
        
        try
        {
            // 异步执行删除操作
            await InstanceManager.DeleteAsync(instance.Id);
            
            // 从 UI 集合中移除
            Instances.Remove(instance);
            SelectedInstance = null;
            
            NotificationService.Show($"已删除实例: {instance.Name}", HintType.Success);
        }
        catch (Exception ex)
        {
            NotificationService.Show($"删除实例失败: {ex.Message}", HintType.Error);
            // 刷新列表以恢复显示
            RefreshInstances();
        }
    }

    public void OpenInstanceFolder(MinecraftInstance instance)
    {
        if (Directory.Exists(instance.InstanceFolder))
            System.Diagnostics.Process.Start("explorer.exe", instance.InstanceFolder);
    }

    public void LoadMods()
    {
        Mods.Clear();
        if (SelectedInstance == null) return;

        var mods = ModManager.ScanMods(SelectedInstance.ModsFolder);
        foreach (var mod in mods)
            Mods.Add(mod);
    }

    public void ToggleMod(ModInfo mod)
    {
        mod.IsEnabled = !mod.IsEnabled;
        ModManager.ToggleMod(mod.FilePath, mod.IsEnabled);
        LoadMods();
    }

    public void DeleteMod(ModInfo mod)
    {
        ModManager.DeleteMod(mod.FilePath);
        LoadMods();
        NotificationService.Show($"已删除 Mod: {mod.DisplayName}", HintType.Info);
    }

    public void OpenModsFolder()
    {
        if (SelectedInstance != null && Directory.Exists(SelectedInstance.ModsFolder))
            System.Diagnostics.Process.Start("explorer.exe", SelectedInstance.ModsFolder);
    }
}
