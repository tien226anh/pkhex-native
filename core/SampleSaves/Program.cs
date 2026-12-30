using PKHeX.Core;
using SampleSaves;

var directory = args.Length > 0 ? args[0] : "core/out/samples";
Directory.CreateDirectory(directory);
File.WriteAllBytes(Path.Combine(directory, "black2.sav"), Samples.Create(GameVersion.B2));
File.WriteAllBytes(Path.Combine(directory, "brilliant-diamond.bin"), Samples.Create(GameVersion.BD));
Console.WriteLine($"Sample saves written to {Path.GetFullPath(directory)}");
