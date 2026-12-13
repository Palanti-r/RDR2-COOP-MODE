using System;
using System.IO;
using System.Linq;
using RDR2Coop.Net;

if (args.Length != 1 || !Directory.Exists(args[0]) || Directory.EnumerateFileSystemEntries(args[0]).Any())
    throw new ArgumentException("Supply an empty package staging directory.");

var result = PlayableNpcProfiles.InstallProfiles(args[0], PlayableNpcProfiles.ReadBuiltInTable(), null);
var guests = CharacterPolicy.Guests.Select(g => g.model).Where(CharacterPolicy.NeedsDefaultOutfit)
    .ToHashSet(StringComparer.OrdinalIgnoreCase);
if (!guests.SetEquals(result.models) || guests.Count != result.models.Length)
    throw new InvalidDataException("Packaged profiles do not match the NPC guest menu.");
Console.WriteLine($"Generated LML replacement for {guests.Count} NPC guests.");
