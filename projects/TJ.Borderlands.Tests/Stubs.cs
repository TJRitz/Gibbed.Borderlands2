// Harness-only stubs so the real Mission view models compile outside
// WPF/Caliburn. MessageBox records which branch ran and auto-answers
// Yes to Yes/No prompts, so the delete flow can be asserted headless.

using System;
using System.ComponentModel;
using Gibbed.Borderlands2.GameInfo;

namespace System.ComponentModel.Composition
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method)]
    internal sealed class ExportAttribute : Attribute
    {
        public ExportAttribute(Type contractType) { }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
    internal sealed class ImportAttribute : Attribute
    {
        public ImportAttribute(Type contractType) { }
    }

    [AttributeUsage(AttributeTargets.Constructor)]
    internal sealed class ImportingConstructorAttribute : Attribute
    {
    }
}

namespace System.Windows
{
    internal enum Visibility
    {
        Visible = 0,
        Hidden = 1,
        Collapsed = 2,
    }

    // Minimal stand-ins so Bl1InventoryViewModel's picker
    // dialog call compiles headless (fix10 follow-up tests).
    internal class Window
    {
        public Window Owner { get; set; }
        public bool? ShowDialog() { return true; }
        public void Show() { }
        public void Close() { }
    }

    internal class Application
    {
        public static Application Current { get; } = new Application();
        public Window MainWindow { get; set; }
    }

    internal enum MessageBoxButton
    {
        OK = 0,
        OKCancel = 1,
        YesNoCancel = 3,
        YesNo = 4,
    }

    internal enum MessageBoxImage
    {
        None = 0,
        Hand = 16,
        Question = 32,
        Exclamation = 48,
        Asterisk = 64,
        Warning = 48,
        Information = 64,
    }

    internal enum MessageBoxResult
    {
        None = 0,
        OK = 1,
        Cancel = 2,
        Yes = 6,
        No = 7,
    }

    internal static class MessageBox
    {
        public static string LastText;
        public static string LastCaption;
        public static int ShowCount;

        public static MessageBoxResult Show(string messageBoxText)
        {
            return Record(messageBoxText, null, MessageBoxButton.OK);
        }

        public static MessageBoxResult Show(string messageBoxText, string caption)
        {
            return Record(messageBoxText, caption, MessageBoxButton.OK);
        }

        public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button)
        {
            return Record(messageBoxText, caption, button);
        }

        public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon)
        {
            return Record(messageBoxText, caption, button);
        }

        private static MessageBoxResult Record(string text, string caption, MessageBoxButton button)
        {
            LastText = text;
            LastCaption = caption;
            ShowCount++;
            return button == MessageBoxButton.YesNo || button == MessageBoxButton.YesNoCancel
                ? MessageBoxResult.Yes
                : MessageBoxResult.OK;
        }
    }
}

namespace Gibbed.Borderlands2.SaveEdit
{
    // 1.4.1: MissionViewModel now calls ThemedMessageBox; the
    // harness delegates to the recording MessageBox stub so
    // branch checks keep working.
    internal static class ThemedMessageBox
    {
        public static System.Windows.MessageBoxResult Show(string text)
        {
            return System.Windows.MessageBox.Show(text);
        }

        public static System.Windows.MessageBoxResult Show(string text, string caption)
        {
            return System.Windows.MessageBox.Show(text, caption);
        }

        public static System.Windows.MessageBoxResult Show(string text, string caption, System.Windows.MessageBoxButton button)
        {
            return System.Windows.MessageBox.Show(text, caption, button);
        }

        public static System.Windows.MessageBoxResult Show(string text, string caption, System.Windows.MessageBoxButton button, System.Windows.MessageBoxImage icon)
        {
            return System.Windows.MessageBox.Show(text, caption, button, icon);
        }
    }
}

namespace Caliburn.Micro
{
    internal class PropertyChangedBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        // Caliburn's real base carries Refresh() (raise every
        // property); the stub mirrors it so editor view models
        // that hide it with `new` compile warning-free here too.
        public virtual void Refresh()
        {
            this.NotifyOfPropertyChange(string.Empty);
        }

        public void NotifyOfPropertyChange(string propertyName)
        {
            var handler = this.PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }
}

namespace Gibbed.Borderlands2.SaveEdit
{
    // Harness stubs for the Mods engines (TextMods/SdkMods):
    // AppData lands in a temp folder the tests control.
    internal static class AppPaths
    {
        public static string AppDataFolder
        {
            get
            {
                var folder = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(), "tj-editor-harness-appdata");
                System.IO.Directory.CreateDirectory(folder);
                return folder;
            }
        }

        public static string CommunityItemsCachePath
        {
            get { return System.IO.Path.Combine(AppDataFolder, "community-items.json"); }
        }

        public static string CommunityScreenshotsFolder
        {
            get { return System.IO.Path.Combine(AppDataFolder, "community-screenshots"); }
        }

        public static string GameBackupsFolder
        {
            get
            {
                var folder = System.IO.Path.Combine(AppDataFolder, "game-backups");
                System.IO.Directory.CreateDirectory(folder);
                return folder;
            }
        }
    }

    internal static class ErrorLog
    {
        public static void Log(string message, Exception exception = null)
        {
            Console.WriteLine("  (error log) " + message +
                (exception == null ? "" : " — " + exception.Message));
        }
    }
}

namespace Gibbed.Borderlands2.SaveEdit
{
    // Harness stub: the real FriendlyPartName is a large
    // name-resolution table in HybridViewModel.cs; describer
    // tests only need a stable non-null rendering.
    internal static class HybridViewModel
    {
        internal static string FriendlyPartName(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return "None";
            }

            var index = path.LastIndexOf('.');
            return (index < 0 ? path : path.Substring(index + 1)).Replace('_', ' ');
        }
    }
}

namespace Gibbed.Borderlands2.SaveEdit
{
    // Harness stubs for GearStats/PickerBuilder/GamePatcher
    // dependencies the tests do not exercise. GamePatcher
    // itself is compiled for real (BL1 patch tests).
    internal static class SettingsViewModel
    {
        internal static bool CurrentSyncAllCapChosen
        {
            get { return false; }
        }

        internal static int CurrentSyncAllCapLevel
        {
            get { return 80; }
        }

        internal static string CurrentGameExePath(GameKind game)
        {
            return "";
        }
    }

    internal sealed class SkillDefinition
    {
        public string DisplayName { get; set; }
        public string Code { get; set; }
    }

    internal static class SkillsViewModel
    {
        internal static SkillDefinition GetSkillDefinition(string code)
        {
            return null;
        }

        internal static SkillDefinition GetSkillDefinitionByName(string skillName)
        {
            return null;
        }

        internal static string GetSkillName(string skillCode)
        {
            if (string.IsNullOrEmpty(skillCode) == true)
            {
                return skillCode;
            }

            var index = skillCode.LastIndexOf('.');
            return index < 0 ? skillCode : skillCode.Substring(index + 1);
        }

        internal static string SplitSkillName(string skillName)
        {
            return skillName;
        }
    }

    // Stub for the BL1 picker dialog window (the real one
    // is XAML; the harness never opens it).
    internal class Bl1PickerWindow : System.Windows.Window
    {
        public Bl1PickerWindow(Bl1InventoryViewModel viewModel)
        {
        }
    }

#if PARTSGUIDE
    // Stub for the Parts Guide window (real one is XAML;
    // the harness compiles the view model + catalog only).
    internal class PartsGuideWindow : System.Windows.Window
    {
        public PartsGuideWindow(PartsGuideViewModel viewModel)
        {
        }
    }
#endif

    // Stub for TJPerfect (TPS stat checks exercise GetPresetParts
    // / PerfectNote only): part slots + asset pools.
    internal class BaseWeaponViewModel
    {
        public string SightPart { get; set; }
        public string GripPart { get; set; }
        public string StockPart { get; set; }
        public string Accessory1Part { get; set; }
        public string Accessory2Part { get; set; }
        public System.Collections.Generic.List<string> SightPartAssets { get; set; } = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<string> GripPartAssets { get; set; } = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<string> StockPartAssets { get; set; } = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<string> Accessory1PartAssets { get; set; } = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<string> Accessory2PartAssets { get; set; } = new System.Collections.Generic.List<string>();
    }
}
