// Test windows: TestWin.exe <count> <x> <y>
// Picture of all buttons: TestWin.exe glyphs <file.png>
if (args[0] == "glyphs") { Glyphs(args[1]); return; }
ApplicationConfiguration.Initialize();
int n = int.Parse(args[0]), x = int.Parse(args[1]), y = int.Parse(args[2]);
var colors = new[] { Color.SteelBlue, Color.SeaGreen, Color.IndianRed, Color.Goldenrod, Color.MediumPurple };
for (int i = 0; i < n; i++)
    new Form { Text = "T" + (i + 1), BackColor = colors[i % 5], StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(x + i * 20, y + i * 60, 600, 400) }.Show();
Application.Run();

static void Glyphs(string file)
{
    var all = new[] { (Hochkant.Glyph.Left, 3), (Hochkant.Glyph.Multi, 3), (Hochkant.Glyph.Multi, 2), (Hochkant.Glyph.Order, 3) };
    using var sheet = new Bitmap(all.Length * 150, 380);
    using var g = Graphics.FromImage(sheet);
    g.Clear(Color.SlateGray);
    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
    for (int i = 0; i < all.Length; i++)
        foreach (bool hover in new[] { false, true })
        {
            int h = all[i].Item1 == Hochkant.Glyph.Left ? 84 : 34;
            using var b = new Bitmap(34, h);
            using (var bg = Graphics.FromImage(b)) Hochkant.Overlay.Draw(bg, 34, h, all[i].Item1, all[i].Item2, hover);
            g.DrawImage(b, i * 150 + 7, hover ? 200 : 10, h == 34 ? 136 : 68, h == 34 ? 136 : 168);
        }
    sheet.Save(file);
}
