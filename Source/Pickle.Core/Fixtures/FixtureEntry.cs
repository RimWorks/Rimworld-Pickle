using System;
using System.Collections.Generic;

namespace RimWorks.Pickle.Core.Fixtures;

/// <summary>One fixture file a suite can see, which folder it came from, and whether it is the copy that loads.</summary>
public class FixtureEntry {
  /// <summary>Initializes a new instance.</summary>
  /// <param name="name">The fixture's name, without the file extension.</param>
  /// <param name="fullPath">The path to the file this entry describes.</param>
  /// <param name="isRecorded">Whether this copy was written by Save fixture rather than committed with the mod.</param>
  /// <param name="hiddenPaths">Every other copy of this name this entry hides, empty when it hides nothing.</param>
  /// <param name="hiddenBy">The copy that loads in place of this one, or <c>null</c> when this one loads.</param>
  /// <param name="sizeBytes">The file's size in bytes.</param>
  /// <param name="modified">When the file was last written.</param>
  public FixtureEntry(
      string name,
      string fullPath,
      bool isRecorded,
      IReadOnlyList<string> hiddenPaths,
      string? hiddenBy,
      long sizeBytes,
      DateTime modified) {
    Name = name;
    FullPath = fullPath;
    IsRecorded = isRecorded;
    HiddenPaths = hiddenPaths;
    HiddenBy = hiddenBy;
    SizeBytes = sizeBytes;
    Modified = modified;
  }

  /// <summary>The fixture's name, without the file extension.</summary>
  public string Name { get; }

  /// <summary>The path to the file this entry describes.</summary>
  public string FullPath { get; }

  /// <summary>Written by Save fixture rather than committed with the mod.</summary>
  public bool IsRecorded { get; }

  /// <summary>The lower priority copies of this name, which no run loads while this one exists.</summary>
  public IReadOnlyList<string> HiddenPaths { get; }

  /// <summary>The copy that loads in place of this one, or <c>null</c> when this one loads.</summary>
  public string? HiddenBy { get; }

  /// <summary>The copies this entry hides, comma separated, or <c>null</c> when it hides nothing.</summary>
  public string? ShadowedPath => HiddenPaths.Count == 0 ? null : string.Join(", ", HiddenPaths);

  /// <summary>Another copy of the same name wins over this one, so no run will load it.</summary>
  public bool IsShadowed => HiddenBy != null;

  /// <summary>The file's size in bytes.</summary>
  public long SizeBytes { get; }

  /// <summary>When the file was last written.</summary>
  public DateTime Modified { get; }
}
