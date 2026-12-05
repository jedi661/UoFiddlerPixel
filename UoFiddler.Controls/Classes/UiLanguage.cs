/***************************************************************************
 *
 * Language of the newer windows (German / English), selectable in the menu Settings ▸ Language and in the MultiEditor.
 * Stored in <AppData>/UiLanguage.json. UiLanguage.T("Deutsch", "English") picks the text, Changed tells open windows.
 *
 * "THE BEER-WARE LICENSE"
 * As long as you retain this notice you can do whatever you want with
 * this stuff. If we meet some day, and you think this stuff is worth it,
 * you can buy me a beer in return.
 *
 ***************************************************************************/

using System;
using System.IO;
using System.Text.Json;

namespace UoFiddler.Controls.Classes
{
    public static class UiLanguage
    {
        private sealed class Stored
        {
            public bool German { get; set; } = true;
        }

        private static bool? _german;

        /// <summary>Raised after the language was switched (open windows rebuild their texts)</summary>
        public static event Action Changed;

        private static string FilePath => Path.Combine(Options.AppDataPath ?? AppContext.BaseDirectory, "UiLanguage.json");

        /// <summary>True once a choice was stored (otherwise the default German is used)</summary>
        public static bool HasSetting
        {
            get
            {
                try
                {
                    return File.Exists(FilePath);
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool German
        {
            get
            {
                if (_german == null)
                {
                    _german = true;
                    try
                    {
                        if (File.Exists(FilePath))
                        {
                            _german = JsonSerializer.Deserialize<Stored>(File.ReadAllText(FilePath))?.German ?? true;
                        }
                    }
                    catch
                    {
                        _german = true;
                    }
                }

                return _german.Value;
            }
            set
            {
                bool changed = _german != value;
                _german = value;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                    File.WriteAllText(FilePath, JsonSerializer.Serialize(new Stored { German = value }));
                }
                catch
                {
                    // the choice still applies for this run
                }

                if (changed)
                {
                    Changed?.Invoke();
                }
            }
        }

        public static string T(string de, string en)
        {
            return German ? de : en;
        }
    }
}
