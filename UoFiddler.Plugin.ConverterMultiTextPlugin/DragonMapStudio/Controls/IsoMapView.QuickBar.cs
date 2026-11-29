// /***************************************************************************
//  *
//  * Dragon Map Studio – CGI view: small public helpers for the WorldForge quick bar (changes as one undo step).
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Linq;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls
{
    public partial class IsoMapView
    {
        /// <summary>The map shown (null = none).</summary>
        public MapData MapShown => _map;

        /// <summary>Applies static / land changes as one undo step and redraws.</summary>
        public void ApplyChanges(List<StaticChange> statics, List<LandChange> land, string message)
        {
            if (_map == null || ((statics == null || statics.Count == 0) && (land == null || land.Count == 0)))
            {
                Message?.Invoke(this, message + " – nichts zu ändern.");
                return;
            }
            _selection.Clear();
            _map.Apply(statics ?? new List<StaticChange>(), land ?? new List<LandChange>());
            Refresh(true);
            MapChanged?.Invoke(this, EventArgs.Empty);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            Message?.Invoke(this, message);
        }

        /// <summary>Raises / lowers only the land of the marked area (statics stay).</summary>
        public void RaiseAreaLandOnly(int dz)
        {
            if (_map == null || _area.IsEmpty)
            {
                Message?.Invoke(this, "Erst einen Bereich markieren (Werkzeug 'Bereich').");
                return;
            }
            var land = new List<LandChange>();
            for (int y = _area.Top; y < _area.Bottom; y++)
            {
                for (int x = _area.Left; x < _area.Right; x++)
                {
                    int i = y * _map.Width + x;
                    land.Add(new LandChange { Index = i, OldId = _map.Tiles[i], OldZ = _map.Z[i], NewId = _map.Tiles[i], NewZ = (sbyte)Math.Clamp(_map.Z[i] + dz, -128, 127) });
                }
            }
            ApplyChanges(null, land, $"Land im Bereich um {dz:+0;-0} (Statics bleiben).");
        }

        /// <summary>Selects all statics of the marked area with the ids of the current selection (e.g. all water statics of a coast).</summary>
        public int SelectSameInArea()
        {
            if (_map == null || _area.IsEmpty || _selection.Count == 0)
            {
                Message?.Invoke(this, "Erst ein Static wählen und einen Bereich markieren.");
                return 0;
            }
            var ids = new HashSet<ushort>(_selection.Select(s => s.Id));
            _selection.Clear();
            for (int y = _area.Top; y < _area.Bottom; y++)
            {
                for (int x = _area.Left; x < _area.Right; x++)
                {
                    foreach (StaticItem s in _map.StaticsAt(x, y))
                    {
                        if (ids.Contains(s.Id))
                        {
                            _selection.Add(s);
                        }
                    }
                }
            }
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            Message?.Invoke(this, $"{_selection.Count} gleiche Statics im Bereich gewählt.");
            return _selection.Count;
        }
    }
}
