// /***************************************************************************
//  *
//  * Dragon Map Studio – the castle / house generator of the MultiEditor is compiled into this plugin as linked source
//  * (CastleBuilder.cs, HouseGenerator.cs, HouseTemplate.cs, StructureBuilder.cs, MultiFormats.cs, EditorSettings.cs).
//  * StructureBuilder needs the editor tile type of the MultiEditor only for two helpers the studio does not use: this small
//  * stand-in keeps the linked source unchanged.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

namespace UoFiddler.Plugin.MultiEditor.Classes
{
    /// <summary>Stand-in for the editor tile of the MultiEditor (only what StructureBuilder reads).</summary>
    public class MultiTile
    {
        public ushort Id { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public bool IsVirtualFloor { get; set; }
        public bool IsDeco { get; set; }
    }
}
