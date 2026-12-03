// Added 2026-12-03 (TJRitz fork): local replacement for the
// Gibbed.Gearbox.WPF ShortcutParser, paired with the local
// InputBindingTrigger (see Helpers/InputBindingTrigger.cs for
// why). Parsing is unchanged from the Gearbox original: a
// "[Shortcut Control+C]" trigger text becomes a KeyBinding
// carried by an InputBindingTrigger.

using System;
using System.Linq;
using System.Windows.Input;
using System.Windows.Interactivity;

namespace Gibbed.Borderlands2.SaveEdit
{
    public static class ShortcutParser
    {
        public static bool CanParse(string triggerText)
        {
            return string.IsNullOrWhiteSpace(triggerText) == false &&
                   triggerText.Contains("Shortcut") == true;
        }

        public static TriggerBase CreateTrigger(string triggerText)
        {
            var triggerDetail = triggerText
                .Replace("[", string.Empty)
                .Replace("]", string.Empty)
                .Replace("Shortcut", string.Empty)
                .Trim();

            var allKeys = triggerDetail.Split('+');
            var key = (Key)Enum.Parse(typeof(Key), allKeys.Last());

            var modifierKeys = allKeys
                .Take(allKeys.Count() - 1)
                .Aggregate(
                     ModifierKeys.None,
                     (c, mk) => c | (ModifierKeys)Enum.Parse(typeof(ModifierKeys), mk));

            var keyBinding = new KeyBinding(new InputBindingTrigger(), key, modifierKeys);
            var trigger = new InputBindingTrigger()
            {
                InputBinding = keyBinding,
            };
            return trigger;
        }
    }
}
