using PKHeX.Core;
using SampleSaves;

var directory = args.Length > 0 ? args[0] : "core/out/samples";
Directory.CreateDirectory(directory);
File.WriteAllBytes(Path.Combine(directory, "black2.sav"), Samples.Create(GameVersion.B2));
File.WriteAllBytes(Path.Combine(directory, "brilliant-diamond.bin"), Samples.Create(GameVersion.BD));
File.WriteAllBytes(Path.Combine(directory, "red.sav"), Blanks.Create(SaveFileType.RBY));
File.WriteAllBytes(Path.Combine(directory, "emerald.sav"), Blanks.Create(SaveFileType.Emerald));
File.WriteAllBytes(Path.Combine(directory, "ruby.sav"), Blanks.Create(SaveFileType.RS));
File.WriteAllBytes(Path.Combine(directory, "platinum.sav"), Blanks.Create(SaveFileType.Pt));
File.WriteAllBytes(Path.Combine(directory, "soulsilver.sav"), Blanks.Create(SaveFileType.HGSS));
File.WriteAllBytes(Path.Combine(directory, "black.sav"), Samples.Create(GameVersion.B));
File.WriteAllBytes(Path.Combine(directory, "battle-revolution.bin"), Blanks.Create(SaveFileType.BattleRevolution));
File.WriteAllBytes(Path.Combine(directory, "sword.bin"), Blanks.Create(SaveFileType.SWSH));
Console.WriteLine($"Sample saves written to {Path.GetFullPath(directory)}");
