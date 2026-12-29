// Testfenster: TestWin.exe <Anzahl> <x> <y>
ApplicationConfiguration.Initialize();
int n = int.Parse(args[0]), x = int.Parse(args[1]), y = int.Parse(args[2]);
var colors = new[] { Color.SteelBlue, Color.SeaGreen, Color.IndianRed, Color.Goldenrod, Color.MediumPurple };
for (int i = 0; i < n; i++)
    new Form { Text = "T" + (i + 1), BackColor = colors[i % 5], StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(x + i * 20, y + i * 60, 600, 400) }.Show();
Application.Run();
