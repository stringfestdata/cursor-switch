using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Serialization;

namespace CursorSwitch {
    public class CursorRole {
        public string Name, Source, FileName;
        public byte[] Image;
        public bool Expand;
    }

    public class Profile {
        public int Version;
        public int? BaseSize, PointerSize, Style, Color, SchemeSource, IndicatorSize, IndicatorColor;
        public string Scheme;
        public int CaretWidth, Trails;
        public bool Indicator, LocateOnCtrl;
        public CursorRole[] Roles;

        internal static readonly string[] RoleNames = {
            "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No",
            "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person"
        };
        static readonly XmlSerializer serializer = new XmlSerializer(typeof(Profile));
        internal const int ImageLimit = 4 * 1024 * 1024;

        public string Summary() {
            string[] styles = { "White", "Black", "Inverted", "White", "Black", "Inverted" };
            int s = Style ?? 0, c = Color ?? 0;
            string color = s == 6 ? String.Format("#{0:X2}{1:X2}{2:X2}", c & 255, (c >> 8) & 255, (c >> 16) & 255) : styles[s];
            return String.Format("{0} pointer   /   Size {1}   /   Text indicator {2}", color,
                PointerSize ?? Math.Max(1, (BaseSize ?? 32) / 16 - 1), Indicator ? "on" : "off");
        }
        static void Range(int? value, int lo, int hi) {
            if (value.HasValue && (value < lo || value > hi)) throw new InvalidDataException("Setting outside its supported range.");
        }
        public void Validate() {
            if (Version != 1 || Roles == null || Roles.Length != RoleNames.Length ||
                !Roles.Select(r => r == null ? null : r.Name).OrderBy(x => x).SequenceEqual(RoleNames.OrderBy(x => x)))
                throw new InvalidDataException("Incomplete or unsupported cursor profile.");
            Range(BaseSize, 16, 256); Range(PointerSize, 1, 15); Range(Style, 0, 6); Range(Color, 0, 0xffffff);
            Range(SchemeSource, 0, 3); Range(IndicatorSize, 1, 20); Range(IndicatorColor, 0, 0xffffff);
            Range(CaretWidth, 1, 20); Range(Trails, 0, 16);
            if (Scheme != null && (Scheme.Length > 256 || Scheme.Any(Char.IsControl)))
                throw new InvalidDataException("Invalid cursor scheme name.");
            foreach (CursorRole r in Roles) {
                if (r.Source == "absent" || r.Source == "empty") {
                    if (r.FileName != null || r.Image != null) throw new InvalidDataException("Unexpected cursor data.");
                    continue;
                }
                if (r.Source != "windows" && r.Source != "generated" && r.Source != "embedded")
                    throw new InvalidDataException("Unknown cursor source.");
                if (r.FileName == null || !Regex.IsMatch(r.FileName, @"\A[\p{L}\p{N}_() .-]{1,120}\.(cur|ani)\z", RegexOptions.IgnoreCase)
                    || Regex.IsMatch(r.FileName, @"\A(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)", RegexOptions.IgnoreCase))
                    throw new InvalidDataException("Invalid cursor filename.");
                if (r.Source == "windows") {
                    if (r.Image != null) throw new InvalidDataException("Unexpected system cursor data.");
                } else {
                    byte[] b = r.Image;
                    if (b == null || b.Length < 12 || b.Length > ImageLimit)
                        throw new InvalidDataException("Missing or oversized cursor image.");
                    bool animated = r.FileName.EndsWith(".ani", StringComparison.OrdinalIgnoreCase);
                    bool valid = animated ? (BitConverter.ToUInt32(b, 0) == 0x46464952 && BitConverter.ToUInt32(b, 8) == 0x4e4f4341)
                        : (BitConverter.ToUInt32(b, 0) == 0x00020000 && BitConverter.ToUInt16(b, 4) != 0);
                    if (!valid) throw new InvalidDataException("Invalid image for " + r.Name + ".");
                }
            }
        }
        public static Profile Read(string path) {
            using (var file = File.OpenRead(path))
            using (var zip = new GZipStream(file, CompressionMode.Decompress))
            using (var xml = XmlReader.Create(zip, new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 100000000
            })) {
                var p = (Profile)serializer.Deserialize(xml);
                p.Validate();
                return p;
            }
        }
        public void Save(string path) {
            Validate();
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var zip = new GZipStream(file, CompressionLevel.Optimal)) serializer.Serialize(zip, this);
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            } finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
        internal static string Hash(byte[] bytes) {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }
        internal static Profile Clean(Profile current) {
            var stock = new Dictionary<string, string> {
                {"Arrow","arrow.cur"}, {"Help","helpsel.cur"}, {"AppStarting","working.ani"}, {"Wait","busy.ani"},
                {"NWPen","pen.cur"}, {"No","unavail.cur"}, {"SizeNS","ns.cur"}, {"SizeWE","ew.cur"},
                {"SizeNWSE","nwse.cur"}, {"SizeNESW","nesw.cur"}, {"SizeAll","move.cur"}, {"UpArrow","up.cur"},
                {"Hand","link.cur"}, {"Pin","pin.cur"}, {"Person","person.cur"}
            };
            return new Profile {
                Version = 1, BaseSize = 32, PointerSize = 1, Style = 0, Color = current.Color,
                Scheme = "Windows Aero", SchemeSource = 2, Indicator = false, IndicatorSize = current.IndicatorSize,
                IndicatorColor = current.IndicatorColor, CaretWidth = 1, Trails = 0, LocateOnCtrl = false,
                Roles = RoleNames.Select(n => new CursorRole { Name = n, Expand = true,
                    Source = stock.ContainsKey(n) ? "windows" : "empty",
                    FileName = stock.ContainsKey(n) ? "aero_" + stock[n] : null }).ToArray()
            };
        }
    }
}
