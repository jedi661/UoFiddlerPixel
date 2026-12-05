/***************************************************************************
 *
 * Remembers windows: position, size, maximised, plus any values a window wants to keep (last style, options, folder …).
 * WindowMemory.Attach(form, "Key") restores on load and stores on close; Get / Set / GetJson / SetJson for values.
 * Stored in <AppData>/WindowMemory.json.
 *
 * "THE BEER-WARE LICENSE"
 * As long as you retain this notice you can do whatever you want with
 * this stuff. If we meet some day, and you think this stuff is worth it,
 * you can buy me a beer in return.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace UoFiddler.Controls.Classes
{
    public static class WindowMemory
    {
        public sealed class Entry
        {
            public int X { get; set; }
            public int Y { get; set; }
            public int Width { get; set; }
            public int Height { get; set; }
            public bool Maximized { get; set; }
            public Dictionary<string, string> Values { get; set; } = new Dictionary<string, string>();
        }

        private static Dictionary<string, Entry> _entries;

        private static string FilePath => Path.Combine(Options.AppDataPath ?? AppContext.BaseDirectory, "WindowMemory.json");

        private static Dictionary<string, Entry> Entries
        {
            get
            {
                if (_entries != null)
                {
                    return _entries;
                }

                try
                {
                    if (File.Exists(FilePath))
                    {
                        _entries = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(FilePath));
                    }
                }
                catch
                {
                    _entries = null;
                }

                return _entries ??= new Dictionary<string, Entry>();
            }
        }

        private static Entry For(string key)
        {
            if (!Entries.TryGetValue(key, out Entry e))
            {
                Entries[key] = e = new Entry();
            }

            return e;
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(Entries, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
                // not important enough to bother the user
            }
        }

        /// <summary>
        /// Restores position / size when the window opens (only if it is still on a screen) and stores them when it closes
        /// </summary>
        public static void Attach(Form form, string key)
        {
            form.Load += (_, _) =>
            {
                if (!Entries.TryGetValue(key, out Entry e) || e.Width < 200 || e.Height < 150)
                {
                    return;
                }

                var r = new Rectangle(e.X, e.Y, e.Width, e.Height);
                if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(r.X + 40, r.Y + 10, Math.Max(1, r.Width - 80), 40))))
                {
                    return;
                }

                form.StartPosition = FormStartPosition.Manual;
                form.Bounds = r;
                if (e.Maximized)
                {
                    form.WindowState = FormWindowState.Maximized;
                }
            };
            form.FormClosing += (_, _) =>
            {
                Entry e = For(key);
                Rectangle r = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
                e.X = r.X;
                e.Y = r.Y;
                e.Width = r.Width;
                e.Height = r.Height;
                e.Maximized = form.WindowState == FormWindowState.Maximized;
                Save();
            };
        }

        public static string Get(string key, string name, string fallback = null)
        {
            return Entries.TryGetValue(key, out Entry e) && e.Values.TryGetValue(name, out string v) ? v : fallback;
        }

        public static int GetInt(string key, string name, int fallback)
        {
            return int.TryParse(Get(key, name), out int v) ? v : fallback;
        }

        public static bool GetBool(string key, string name, bool fallback)
        {
            return bool.TryParse(Get(key, name), out bool v) ? v : fallback;
        }

        /// <summary>Stores a value (saved with the next Save / window close)</summary>
        public static void Set(string key, string name, object value)
        {
            For(key).Values[name] = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        }

        public static T GetJson<T>(string key, string name) where T : class
        {
            string s = Get(key, name);
            if (string.IsNullOrEmpty(s))
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<T>(s);
            }
            catch
            {
                return null;
            }
        }

        public static void SetJson<T>(string key, string name, T value)
        {
            For(key).Values[name] = JsonSerializer.Serialize(value);
        }
    }
}
