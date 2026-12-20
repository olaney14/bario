using bario.Tiles;
using Serilog;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace bario.Save {
	public sealed class LevelFile {
		public const int CurrentVersion = 1;
		public int Version { get; set; } = CurrentVersion;
		public string Name { get; set; } = "untitled";
		public int ChunkSize { get; set; } = 16;
		public string? song = null;
		public float songVolume = 1f;
		public float songSpeed = 1f;

		// Per-level tile pallete
		// Collect only used tiles
		// Index -> Registry Name
		// 0 : Empty
		// 1 : Tile A
		// ....
		public List<string> Pallete { get; set; } = [];

		// Currently, only Foreground and Background
		public Dictionary<string, LayerData> Layers { get; set; } = [];

		// public BackdropData Backdrop { get; set; } = new();

		// public List<EntityData> Entities { get; set; } = [];

		// Keep extra data around
		[JsonExtensionData]
		public Dictionary<string, JsonElement>? Extra { get; set; }
	}

	public sealed class LayerData {
		// All non-empty chunks
		public List<ChunkData> Chunks { get; set; } = [];

		[JsonExtensionData]
		public Dictionary<string, JsonElement>? Extra { get; set; }
	}

	public sealed class ChunkData {
		// Chunk coordinates
		public int X { get; set; }
		public int Y { get; set; }

		public int[] Tiles { get; set; } = [];

		public List<TileInstanceRecord>? Instances { get; set; }
	}

	public sealed class TileInstanceRecord {
		public int Index { get; set; }
		public Dictionary<string, JsonElement> Data { get; set; } = [];
	}

	public static class LevelSerializer {
		static readonly JsonSerializerOptions Options = new() {
			WriteIndented = true,
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
		};

		public static void Save(string path, LevelFile level) {
			string json = JsonSerializer.Serialize(level, Options);
			// Write to a temp before committing
			// to avoid half-written level data corruption
			string tmp = path + ".tmp";
			File.WriteAllText(tmp, json);
			File.Move(tmp, path, overwrite: true);
		}

		public static LevelFile Load(string path) {
			JsonNode root = JsonNode.Parse(File.ReadAllText(path))
				?? throw new InvalidDataException("Empty level file");

			int version = root["version"]?.GetValue<int>() ?? 1;
			if (version > LevelFile.CurrentVersion) {
				throw new InvalidDataException($"Level version {version} is newer than this build supports.");
			}

			while (version < LevelFile.CurrentVersion) {
				switch (version) {
					default: throw new InvalidDataException($"No migration from version {version}.");
				}
				version++;
				root["version"] = version;
			}

			return root.Deserialize<LevelFile>(Options)
				?? throw new InvalidDataException("Could not read level");
		}

		public static int[] RleEncode(int[] data) {
			List<int> output = [];
			int i = 0;
			
			while (i < data.Length) {
				int value = data[i];
				int run = 1;

				while (i + run < data.Length && data[i + run] == value) {
					run++;
				}

				output.Add(run);
				output.Add(value);

				i += run;
			}

			return [.. output];
		}

		public static int[] RleDecode(int[] pairs, int expectedLength) {
			int[] output = new int[expectedLength];
			int pos = 0;
			for (int i = 0; i + 1 < pairs.Length; i += 2) {
				int count = pairs[i], value = pairs[i + 1];
				for (int j = 0; j < count && pos < expectedLength; j++) output[pos++] = value;
			}
			return output;
		}

		public static class LevelConverter {
			public static LevelFile ToFile(Tiles.TileMap map, string levelName, int chunkSize = 16) {
				LevelFile file = new() { Name = levelName, ChunkSize = chunkSize };
				Dictionary<string, int> palleteIndex = [];

				int PalleteIndexFor(int registryId) {
					if (registryId == -1) { return 0; }

					string name = TileRegistry.GetTileByID(registryId).RegistryName;

					if (!palleteIndex.TryGetValue(name, out int idx)) {
						file.Pallete.Add(name);
						idx = file.Pallete.Count; // Since 0 is empty
						palleteIndex[name] = idx;
					}

					return idx;
				}

				foreach (Tiles.TileLayer layer in new[] { map.Background, map.Foreground }) {
					Dictionary<(int, int), int[]> chunks = [];

					foreach ((int lx, int ly, int cx, int cy, int id) in layer.EnumerateTilesByChunk()) {
						if (!chunks.TryGetValue((cx, cy), out int[]? cells)) {
							cells = new int[chunkSize * chunkSize];
							chunks[(cx, cy)] = cells;
						}

						cells[ly * chunkSize + lx] = PalleteIndexFor(id);
					}

					LayerData layerData = new();
					foreach (((int cx, int cy), int[] cells) in chunks) {
						layerData.Chunks.Add(new ChunkData {
							X = cx,
							Y = cy,
							Tiles = RleEncode(cells)
						});
						// TODO: Tile instance data
					}

					file.Layers[layer.Name] = layerData;
 				}

				return file;
			}

			public static Level FromFile(Game game, LevelFile file) {
				Tiles.TileMap map = new();
				int size = file.ChunkSize;

				foreach (Tiles.TileMapLayer layerKind in Enum.GetValues<Tiles.TileMapLayer>()) {
					if (!file.Layers.TryGetValue(layerKind.ToString(), out LayerData? data)) continue;
					Tiles.TileLayer layer = map.GetLayer(layerKind);

					foreach (ChunkData chunk in data.Chunks) {
						int[] cells = LevelSerializer.RleDecode(chunk.Tiles, size * size);

						for (int i = 0; i < cells.Length; i++) {
							if (cells[i] == 0) continue; // empty

							if (TileRegistry.TryGetID(file.Pallete[cells[i] - 1]) is not int id) continue;
							int x = chunk.X * size + i % size;
							int y = chunk.Y * size + i / size;
							layer.SetTile(x, y, id);
						}
					}
				}

				return new Level(game, map, file.song, file.songVolume, file.songSpeed);
			}
		}
	}
}