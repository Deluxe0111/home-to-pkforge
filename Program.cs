// SPDX-License-Identifier: GPL-3.0-or-later
using PKHeX.Core;
using System.Text.RegularExpressions;
using System.Text;
using System.Buffers.Binary;

if (args.Length != 2) { Console.Error.WriteLine("Usage: HomeToPKForge <HOME dump directory> <new output directory>"); return 2; }
var input = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
if (!Directory.Exists(input) || Directory.Exists(output) || File.Exists(output) ||
    Path.GetRelativePath(input, output) is var rel && !Path.IsPathRooted(rel) && rel != ".." && !rel.StartsWith(".." + Path.DirectorySeparatorChar))
{ Console.Error.WriteLine("Choose an existing input and a NEW output directory outside it."); return 2; }
// HOME Live creates Box 001, Box 002, ...; PKForge parses a leading box
// number and a leading slot number, both one-based. Never use species as slot.
var boxes = new SortedDictionary<int, string>();
foreach (var directory in Directory.EnumerateDirectories(input))
{
    var match = Regex.Match(Path.GetFileName(directory), @"^Box\s+(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    if (!match.Success) continue;
    if (!int.TryParse(match.Groups[1].Value, out var number) || number < 1 || number > 300 || !boxes.TryAdd(number, directory))
    { Console.Error.WriteLine($"Invalid or duplicate HOME box number (expected 1–300): {directory}"); return 2; }
}
if (boxes.Count == 0) { Console.Error.WriteLine("No Box 001-style folders found. Select the parent HOME dump folder."); return 2; }
var files = new List<(string Path, int Box, int Slot)>();
foreach (var (box, directory) in boxes)
{
    var entries = Directory.EnumerateFiles(directory).Where(IsHomeFile).OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase).ThenBy(p => p, StringComparer.Ordinal).ToArray();
    if (entries.Length > 30) { Console.Error.WriteLine($"Box {box} contains {entries.Length} decrypted files; expected at most 30. No output written."); return 2; }
    for (int i = 0; i < entries.Length; i++) files.Add((entries[i], box, i + 1));
}
var recognised = files.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
var unexpected = Directory.EnumerateFiles(input, "*", SearchOption.AllDirectories).Where(IsHomeFile).Where(f => !recognised.Contains(f)).ToArray();
if (unexpected.Length != 0) { Console.Error.WriteLine($"{unexpected.Length} .ph4 file(s) are outside the expected box folders, e.g. {unexpected[0]}. No output written."); return 2; }
if (files.Count == 0) { Console.Error.WriteLine("No .ph4 files found."); return 2; }
var mirror = Directory.CreateDirectory(Path.Combine(output, "PKForge")).FullName;
var bank = Directory.CreateDirectory(Path.Combine(mirror, "Bank")).FullName;
// Keep even the empty folders in the exported tree. The app may not create
// trailing empty boxes, since its sync enumerates files rather than folders.
foreach (var box in boxes.Keys) Directory.CreateDirectory(Path.Combine(bank, BoxFolder(box)));
using var report = new StreamWriter(Path.Combine(output, "report.csv"), false, new UTF8Encoding(true));
report.WriteLine("Source,HOMEBox,AssignedSlot,Status,Output,Species,Form,Shiny,AvailableFormats,SelectedFormat,Notes");
int ok = 0, failed = 0, warnings = 0;
foreach (var (file, box, slot) in files)
{
    var source = Path.GetRelativePath(input, file);
    var dest = Path.Combine(bank, BoxFolder(box));
    string outputName = "", format = "", species = "", form = "", shiny = "", available = "";
    var notes = new List<string>();
    try
    {
        var bytes = File.ReadAllBytes(file);
        if (bytes.Length < 216 || BinaryPrimitives.ReadUInt16LittleEndian(bytes) != 4 || BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(16)) != 196)
            throw new InvalidDataException("Not a supported HOME v4 record.");
        var h = new PKH(bytes);
        species = h.Species.ToString(); form = h.Form.ToString(); shiny = h.IsShiny.ToString();
        if (h.Species == 0 || h.IsBadEgg) throw new InvalidDataException("Empty slot or bad egg.");
        var sides = new List<(HomeGameDataFormat Format, IGameDataSide Data)>();
        if (h.DataPK8 is {} a) sides.Add((HomeGameDataFormat.PK8, a));
        if (h.DataPK9 is {} b) sides.Add((HomeGameDataFormat.PK9, b));
        if (h.DataPA8 is {} c) sides.Add((HomeGameDataFormat.PA8, c));
        if (h.DataPB8 is {} d) sides.Add((HomeGameDataFormat.PB8, d));
        if (h.DataPB7 is {} e) sides.Add((HomeGameDataFormat.PB7, e));
        if (h.DataPA9 is {} f) sides.Add((HomeGameDataFormat.PA9, f));
        available = string.Join(";", sides.Select(s => s.Format.ToString()).Concat(h.DataPC9 is null ? Array.Empty<string>() : new[]{"PC9"}));
        if (sides.Count == 0) throw new InvalidDataException("No supported existing game data; not generating replacement data.");
        var latest = h.LatestGameData;
        var choice = sides.FirstOrDefault(s => ReferenceEquals(s.Data, latest));
        if (choice.Data is null) choice = sides[0];
        if (h.DataPK8?.CanGigantamax == true) choice = sides.First(s => s.Format == HomeGameDataFormat.PK8);
        else if (h.DataPA8?.IsAlpha == true) choice = sides.First(s => s.Format == HomeGameDataFormat.PA8);
        else if (h.DataPA9?.IsAlpha == true) choice = sides.First(s => s.Format == HomeGameDataFormat.PA9);
        format = choice.Format.ToString();
        if (sides.Count > 1) notes.Add("Other game-specific blocks retained only in original HOME file");
        if (h.DataPC9 is not null) notes.Add("Champions side data retained only in original HOME file");
        var pk = h.ConvertToPKM(choice.Format) ?? throw new InvalidDataException("PKHeX returned no entity.");
        if (pk.Species != h.Species || pk.Form != h.Form || pk.PID != h.PID || pk.ID32 != h.ID32 || pk.IsShiny != h.IsShiny || pk.EncryptionConstant != h.EncryptionConstant)
            throw new InvalidDataException("Core identity changed during conversion; requires review.");
        if (pk is IHomeTrack track) { if (track.Tracker != h.Tracker) throw new InvalidDataException("HOME tracker changed."); }
        else if (h.Tracker != 0) notes.Add("Target format does not store HOME tracker");
        if (pk is PK8 sw && h.DataPK8?.CanGigantamax == true && !sw.CanGigantamax) throw new InvalidDataException("Gigantamax flag changed.");
        if (pk.OriginalTrainerName != h.OriginalTrainerName || pk.Nickname != h.Nickname) notes.Add("Trainer or nickname text differs");
        if (pk.IV_HP != h.IV_HP || pk.IV_ATK != h.IV_ATK || pk.IV_DEF != h.IV_DEF || pk.IV_SPA != h.IV_SPA || pk.IV_SPD != h.IV_SPD || pk.IV_SPE != h.IV_SPE) notes.Add("IVs differ");
        if (pk.EV_HP != h.EV_HP || pk.EV_ATK != h.EV_ATK || pk.EV_DEF != h.EV_DEF || pk.EV_SPA != h.EV_SPA || pk.EV_SPD != h.EV_SPD || pk.EV_SPE != h.EV_SPE) notes.Add("EVs differ");
        var data = new byte[pk.SIZE_STORED];
        if (pk.WriteDecryptedDataStored(data) != data.Length) throw new InvalidDataException("Unexpected export length.");
        PKM check = pk switch { PK8 => new PK8(data.ToArray()), PK9 => new PK9(data.ToArray()), PA8 => new PA8(data.ToArray()), PA9 => new PA9(data.ToArray()), PB8 => new PB8(data.ToArray()), PB7 => new PB7(data.ToArray()), _ => throw new InvalidDataException("Unknown output format") };
        if (!check.ChecksumValid || check.Species != pk.Species || check.PID != pk.PID || check.ID32 != pk.ID32 || check.Form != pk.Form || check.IsShiny != pk.IsShiny) throw new InvalidDataException("Export round-trip check failed.");
        var speciesNames = GameInfo.GetStrings("en").specieslist;
        var label = speciesNames[pk.Species];
        var clean = string.Concat(label.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        if (clean.Length == 0) clean = $"Species {pk.Species}";
        var filename = $"{slot:000} - {clean}.{pk.Extension}";
        var target = Path.Combine(dest, filename);
        outputName = Path.GetRelativePath(output, target);
        using (var stream = new FileStream(target, FileMode.CreateNew)) stream.Write(data);
        ok++;
        if (notes.Count > 0) warnings++;
        WriteRow(source, box.ToString(), slot.ToString(), notes.Count == 0 ? "OK" : "OK_WITH_NOTES", outputName, species, form, shiny, available, format, string.Join("; ", notes));
    }
    catch (Exception ex)
    {
        failed++;
        WriteRow(source, box.ToString(), slot.ToString(), "FAILED", "", species, form, shiny, available, format, ex.Message);
    }
    if ((ok + failed) % 100 == 0 || ok + failed == files.Count)
        Console.WriteLine($"{ok + failed}/{files.Count} processed; {ok} exported; {failed} failed");
}
Console.WriteLine($"Done: {ok} exported ({warnings} with notes), {failed} failed, {files.Count} input files.\nPKForge folder to copy: {mirror}\nReport: {Path.Combine(output, "report.csv")}");
return failed == 0 ? 0 : 1;
void WriteRow(params string[] columns) { report.WriteLine(string.Join(",", columns.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""))); report.Flush(); }

static bool IsHomeFile(string path) => Path.GetExtension(path).Equals(".ph4", StringComparison.OrdinalIgnoreCase);
static string BoxFolder(int box) => $"{box:00} - Box {box}";
