using System.IO;

namespace BoltDemo
{
    /// <summary>
    /// The design, in millimetres, as built in SolidCraft (vis_M10_ecrou_papillon.sc), with the axis along +Y
    /// (SOLIDWORKS "up") instead of +Z. Bolt: bearing face of the flange at y = 0, head up, shank down.
    /// Nut: its own bearing face at y = 0, hub and wings below; in the assembly that face is 17.25 below the bolt's.
    /// </summary>
    internal sealed class Design
    {
        // Bolt ISO 4162 M10 x 40, class 8.8.
        public const double D = 10;              // nominal diameter
        public const double Pitch = 1.5;
        public const double Length = 40;         // under the head
        public const double ThreadLength = 26;   // b, from the tip
        public const double AcrossFlats = 15;    // s
        public const double FlangeDiameter = 21.8;
        public const double HeadHeight = 10.4;   // k, flange included
        public const double FlangeThickness = 2; // c
        public const double TipChamfer = 1;      // 45 degrees, ISO 4753 chamfered end, to below the minor diameter
        public const double HeadChamferStart = 15;  // 30 degree chamfer on the top of the hexagon, from this diameter
        public const double UnderHeadFillet = 0.6;
        public const double HexFlangeFillet = 0.4;
        public const double FlangeRimFillet = 0.5;
        public const double ExternalMinor = 8.160;  // d3 of M10 x 1.5, for the cosmetic thread

        // Wing nut (DIN 315 type), M10 x 1.5 - 6H.
        public const double HubTopDiameter = 20;
        public const double HubBottomDiameter = 17;
        public const double HubHeight = 10;
        public const double WingThickness = 4;
        public const double WingFillet = 3;
        public const double NutHeight = 24;
        public const double NutSpan = 48;
        public const double InternalMinor = 8.376;  // D1 min of M10 x 1.5 - 6H: the modelled bore

        /// <summary>Wing outline (x, depth below the bearing face), right wing; the left one is its mirror.</summary>
        public static readonly double[][] Wing =
        {
            new[] { 7.0, 1.0 }, new[] { 13.0, 2.5 }, new[] { 24.0, 10.0 }, new[] { 24.0, 20.0 },
            new[] { 20.0, 24.0 }, new[] { 10.0, 24.0 }, new[] { 7.0, 12.0 },
        };

        /// <summary>The 3 outer corners of each wing with an R3 fillet.</summary>
        public static readonly double[][] WingFilletCorners = { new[] { 24.0, 10.0 }, new[] { 24.0, 20.0 }, new[] { 20.0, 24.0 } };

        // Assembly: nut bearing face 17.25 below the bolt bearing face (clamp length; also the thread phase in SolidCraft).
        public const double NutOffset = 17.25;

        public const string Bolt = "VM10-EP-001 Vis H M10x40 a embase.SLDPRT";
        public const string Nut = "VM10-EP-002 Ecrou papillon M10.SLDPRT";
        public const string Assembly = "VM10-EP-000 Ensemble vis ecrou.SLDASM";
        public const string Drawing = "VM10-EP-000 Ensemble vis ecrou.SLDDRW";
        public const string Pdf = "VM10-EP-000 Ensemble vis ecrou.pdf";
        public const string CloseUp = "VM10-EP-000 Filet en prise (gros plan).png";

        public Design(string folder)
        {
            Folder = folder;
        }

        public string Folder { get; }

        public string PathOf(string file) => Path.Combine(Folder, file);

        public string[] AllFiles => new[] { PathOf(Bolt), PathOf(Nut), PathOf(Assembly), PathOf(Drawing), PathOf(Pdf), PathOf(CloseUp) };
    }
}
