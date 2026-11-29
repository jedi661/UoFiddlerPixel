// /***************************************************************************
//  *
//  * WorldForge – coast: since version 72 the coast is built by the coast builder in Core (CoastBuilder, after UO-Caeri) from a
//  * coast style file (DragonData\Kuesten\*.txt). This file only keeps the old project field ("Osi") readable.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System.ComponentModel;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    /// <summary>Old project field (WorldForge 70/71); the coast now comes from the style file named in 'Küsten-Stil'.</summary>
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfOsiSettings : CoastStyle
    {
    }
}
