using bario.Render;
using bario.Save;
using bario.Tiles;
using Serilog;
using System;
using System.Collections.Generic;

namespace bario {
	public class Editor {
		public bool active = false;
		public int selectedTileId = 1;

		public Game Game { get; private set; }

		private LevelHandle level;
		private bool showPickBlockScreen = false;

		// Separate viewports: the UI pass and the world pass can have different
		// transforms, so each one must only ever be written by its own render method.
		private RenderViewport? uiViewport;
		private RenderViewport? worldViewport;

		private List<Tile> tileCache = [];
		private int hoveringTileId = -1;
		private float pickBlockScrollOffset = 0f;
		private bool levelDirty = true;
		private string? saveAs = null;
		private IntPtr windowHandle;
		private Player player;

		const float PANEL_X = 4f;
		const float PANEL_Y = 4f;
		const float PANEL_WIDTH = 64f;
		const float PANEL_HEIGHT = 160f;
		const float TILE_SIZE = 16f;
		const float TILE_PADDING = 2f;
		const float TILE_STEP = TILE_SIZE + TILE_PADDING;
		const float HOVER_SCALE = 1.25f;
		const float SCROLL_SPEED = 8f;

		public Editor(RenderContext ctx, Game game) {
			Texture placement = Texture.LoadFromFile("res/textures/placement.png", ctx);
			TextureRegistry.Register(placement, "placement");
			Texture frame = Texture.LoadFromFile("res/textures/selectedTileFrame.png", ctx);
			TextureRegistry.Register(frame, "selectedTileFrame");
			level = game.Level;
			windowHandle = ctx.Device.Window;
			player = game.Player;
			Game = game;
		}

		// ---------------------------------------------------------------- Update

		public void Update(Input input, Camera camera) {
			if (input.GetKeyJustPressed(SDL3.SDL.Keycode.E)) {
				active = !active;
				if (!active) {
					showPickBlockScreen = false;
					hoveringTileId = -1;
					uiViewport = null;
					worldViewport = null;
				}
			}

			if (!active) return;

			if (input.GetKeyJustPressed(SDL3.SDL.Keycode.G)) {
				showPickBlockScreen = !showPickBlockScreen;
				if (showPickBlockScreen) {
					tileCache = [.. TileRegistry.GetAllTiles()];
				} else {
					hoveringTileId = -1;
				}
			}

			if (showPickBlockScreen) {
				UpdatePickBlockScreen(input);
			}

			if (MouseCaptured(input)) return;
			if (worldViewport == null) return;

			Vec2 mouseWorld = MouseToWorld(input, worldViewport, camera);
			(int tileX, int tileY) = WorldToTile(mouseWorld);

			if (input.GetMouseButtonPressed(MouseButton.Left)) {
				if (TileRegistry.GetTileByID(selectedTileId) is Tile tile) {
					level.Current.TileMap.Foreground.SetTile(tileX, tileY, tile.RegistryID);
					levelDirty = true;
				}
			} else if (input.GetMouseButtonPressed(MouseButton.Right)) {
				level.Current.TileMap.Foreground.ClearTile(tileX, tileY);
				levelDirty = true;
			}

			// Save
			if (levelDirty && input.CtrlCombo(SDL3.SDL.Keycode.S)) {
				if (saveAs is not null) {
					SaveLevel(saveAs);
					Log.Information("Saved level as " + saveAs);
				} else {
					FileDialogs.ShowSave(windowHandle, path => {
						if (path is null) { Log.Information("Save cancelled"); return; }
						SaveLevel(path);
						saveAs = path;
						Log.Information("Saved level as " + path);
					});
				}
			}

			// Open
			if (input.CtrlCombo(SDL3.SDL.Keycode.O)) {
				FileDialogs.ShowOpen(windowHandle, path => {
					if (path is null) { Log.Information("Open cancelled"); return; }
					Log.Information("Loading level from " + path);
					LoadLevel(path);
				});
			}
		}

		// ---------------------------------------------------------------- Render

		public void RenderUI(Input input, RenderPass pass) {
			if (!active) return;

			uiViewport = pass.Viewport;

			pass.DrawTexture(TextureRegistry.GetTexture("selectedTileFrame"), new(8f, 8f));
			if (TileRegistry.GetTileByID(selectedTileId) is Tile tile) {
				pass.DrawTexture(TextureRegistry.GetTexture(tile.texture), new(12f, 12f));
			}

			if (showPickBlockScreen) {
				DrawPickBlockScreen(pass);
			}
		}

		public void RenderWorld(Input input, RenderPass pass) {
			if (!active) return;

			worldViewport = pass.Viewport;

			// Don't draw the placement ghost while the cursor is over the tile panel.
			if (MouseCaptured(input)) return;

			Vec2 mouseWorld = pass.WindowToWorld(input.GetMousePosition(), pass.Camera!);
			(int tileX, int tileY) = WorldToTile(mouseWorld);

			pass.DrawTexture(TextureRegistry.GetTexture("placement"), new(tileX * 16f, tileY * 16f));
		}

		// --------------------------------------------------------------- Helpers

		// Window -> view (via the world pass's viewport) -> world (via the camera).
		// Same path for Update and RenderWorld so the ghost matches the placed tile.
		private static Vec2 MouseToWorld(Input input, RenderViewport viewport, Camera camera) {
			Vec2 view = viewport.WindowToView(input.GetMousePosition());
			return camera.ViewToWorld(view);
		}

		public static (int x, int y) WorldToTile(Vec2 worldPos) {
			return (
				(int)MathF.Floor(worldPos.x / 16f),
				(int)MathF.Floor(worldPos.y / 16f)
			);
		}

		private float ContentHeight => tileCache.Count * TILE_STEP + TILE_PADDING;
		private float MaxScroll => MathF.Max(0f, ContentHeight - PANEL_HEIGHT);

		private bool MouseCaptured(Input input) {
			// Only block world input when the panel is actually visible.
			if (!showPickBlockScreen || uiViewport == null) return false;

			Vec2 m = uiViewport.WindowToView(input.GetMousePosition());
			return m.x >= PANEL_X && m.y >= PANEL_Y
				&& m.x <= PANEL_X + PANEL_WIDTH && m.y <= PANEL_Y + PANEL_HEIGHT;
		}

		private void UpdatePickBlockScreen(Input input) {
			if (uiViewport == null) return;

			// Scroll
			pickBlockScrollOffset -= input.GetScroll() * SCROLL_SPEED;
			pickBlockScrollOffset = Math.Clamp(pickBlockScrollOffset, 0f, MaxScroll);

			// Hit test
			Vec2 mouse = uiViewport.WindowToView(input.GetMousePosition());
			hoveringTileId = -1;

			// Ignore tiles that are scrolled outside the panel's clip rect.
			bool insidePanel = mouse.x >= PANEL_X && mouse.x <= PANEL_X + PANEL_WIDTH
							&& mouse.y >= PANEL_Y && mouse.y <= PANEL_Y + PANEL_HEIGHT;
			if (!insidePanel) return;

			for (int i = 0; i < tileCache.Count; i++) {
				float itemX = PANEL_X + TILE_PADDING;
				float itemY = PANEL_Y + TILE_PADDING + i * TILE_STEP - pickBlockScrollOffset;

				bool hovering = mouse.x >= itemX && mouse.x <= itemX + TILE_SIZE
							 && mouse.y >= itemY && mouse.y <= itemY + TILE_SIZE;

				if (!hovering) continue;

				hoveringTileId = tileCache[i].RegistryID;

				if (input.GetMouseButtonJustPressed(MouseButton.Left)) {
					selectedTileId = hoveringTileId;
				}
				break;
			}
		}

		private void DrawPickBlockScreen(RenderPass pass) {
			pass.DrawFilledRect(new(PANEL_X, PANEL_Y), new(PANEL_WIDTH, PANEL_HEIGHT), RenderContext.CreateColor(20, 20, 20, 220));
			pass.DrawRect(new(PANEL_X, PANEL_Y), new(PANEL_WIDTH, PANEL_HEIGHT), RenderContext.CreateColor(80, 80, 80, 255));

			pass.BeginClip(new(PANEL_X, PANEL_Y), new(PANEL_WIDTH, PANEL_HEIGHT));

			for (int i = 0; i < tileCache.Count; i++) {
				Tile tile = tileCache[i];

				float itemX = PANEL_X + TILE_PADDING;
				float itemY = PANEL_Y + TILE_PADDING + i * TILE_STEP - pickBlockScrollOffset;

				if (itemY + TILE_SIZE < PANEL_Y || itemY > PANEL_Y + PANEL_HEIGHT) continue;

				// Hover state comes from Update so draw and input can't disagree.
				bool hovering = tile.RegistryID == hoveringTileId;
				bool isSelected = tile.RegistryID == selectedTileId;

				var bg = isSelected
					? RenderContext.CreateColor(80, 140, 255, 180)
					: RenderContext.CreateColor(60, 60, 60, 180);
				pass.DrawFilledRect(new(itemX - 1, itemY - 1), new(TILE_SIZE + 2, TILE_SIZE + 2), bg);

				Texture texture = TextureRegistry.GetTexture(tile.texture);

				if (hovering || isSelected) {
					float scaled = TILE_SIZE * HOVER_SCALE;
					float nudge = (scaled - TILE_SIZE) / 2f;
					// Enlarged icon overflows the item cell, so lift the clip briefly.
					pass.PauseClip();
					pass.DrawTexture(texture, new(itemX - nudge, itemY - nudge), new(scaled, scaled));
					pass.ResumeClip();
				} else {
					pass.DrawTexture(texture, new(itemX, itemY), new(TILE_SIZE, TILE_SIZE));
				}
			}

			pass.EndClip();

			if (MaxScroll > 0f) {
				float trackX = PANEL_X + PANEL_WIDTH - 3f;
				float trackHeight = PANEL_HEIGHT;
				float thumbRatio = PANEL_HEIGHT / ContentHeight;
				float thumbHeight = MathF.Max(6f, trackHeight * thumbRatio);
				float thumbY = PANEL_Y + (pickBlockScrollOffset / MaxScroll) * (trackHeight - thumbHeight);

				pass.DrawFilledRect(new(trackX, PANEL_Y), new(2f, trackHeight), RenderContext.CreateColor(40, 40, 40, 255));
				pass.DrawFilledRect(new(trackX, thumbY), new(2f, thumbHeight), RenderContext.CreateColor(160, 160, 160, 255));
			}
		}

		//private const string LEVEL_PREFIX = "res/levels/";

		private void SaveLevel(string where) {
			string name = Path.GetFileNameWithoutExtension(where);
			if (name is null) { return; } // invalid path
			LevelFile data = LevelSerializer.LevelConverter.ToFile(level.Current.TileMap, name);
			LevelSerializer.Save(where, data);
		}

		private void LoadLevel(string where) {
			LevelFile data = LevelSerializer.Load(where);
			Level newLevel = LevelSerializer.LevelConverter.FromFile(Game, data);
			level.LoadNew(newLevel);
		}
	}
}