using Serilog;
using System;
using System.Collections.Generic;
using System.Text;

namespace bario.Tiles {
	internal static class TileRegistry {
		private static readonly List<Tile?> tiles = [];
		private static readonly Dictionary<string, int> registryIDs = [];

		static TileRegistry() {
			Tile tile = new("error");
			Register(tile, "error");
		}

		public static Tile Register(Tile tile, string name) {
			bool placed = false;
			
			for (int i = 0; i < tiles.Count; i++) {
				if (tiles[i] == null) {
					tiles[i] = tile;
					registryIDs[name] = i;
					placed = true;
					break;
				}
			}

			if (!placed) {
				tiles.Add(tile);
				registryIDs[name] = tiles.Count - 1;
			}

			tile.SetRegistryValues(name, registryIDs[name]);
			return tile;
		}

		public static Tile? GetTile(string name) { 
			if (registryIDs.TryGetValue(name, out int ix)) {
				return tiles[ix];
			}

			Log.Warning("Tile {A} not present", name);
			return null;
		}

		public static int GetID(string name) { 
			if (registryIDs.TryGetValue(name, out int ix)) {
				return ix;
			}

			Log.Warning("Tile {A} not present", name);
			return 0;
		}

		public static int? TryGetID(string name) {
			if (registryIDs.TryGetValue(name, out int ix)) {
				return ix;
			}
			return null;
		}

		public static Tile ErrorTile() {
#if DEBUG
			if (tiles[0] is null || tiles[0]!.RegistryName != "error") {
				throw new InvalidOperationException("Error tile was not present");
			}
#endif
			return tiles[0]!;
		}

		public static Tile GetTileByID(int id) { 
			if (id < 0 || id >= tiles.Count) {
				Log.Warning("No tile found for id {A}", id);
				return ErrorTile();
			}

			Tile? tile = tiles[id];
			if (tile == null) {
				Log.Warning("No tile found for id {A}", id);
			}

			return tile!;
		}

		public static IEnumerable<Tile> GetAllTiles() {
			for (int i = 0; i < tiles.Count; i++) {
				if (tiles[i] != null) {
					yield return tiles[i]!;
				}
			}
		}
	}
}
