using bario.Render;
using bario.Tiles;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace bario {
	public class Level {
		public float gravity = 1f;

		//private List<int> tiles = [];
		public TileMap TileMap { get; private set; }
		public LevelBackdrop Backdrop { get; private set; }

		public Level() {
			Backdrop = new LevelBackdrop.BackdropBuilder().Build();
			TileMap = new();
		}

		public Level(TileMap map) {
			Backdrop = new LevelBackdrop.BackdropBuilder().Build();
			TileMap = map;
		}

		public static Level DebugLevel() {
			Level level = new Level {
				Backdrop = new LevelBackdrop.BackdropBuilder()
					.WithBackgroundFill(Common.RGB(0, 0, 0))
					.WithProp(new("tree", 48, 64))
					.WithProp(new LevelBackdrop.BackgroundProp("cloud", -32, 103).WithRandomYOffset(16))
					.Build()
			};

			for (int x = 0; x < 16; x++) {
				level.TileMap.Foreground.SetTile(x, 2, "smile");
			}

			return level;
		}

		public void Update() {

		}

		public void MoveAndSlide(Player player) {
			Collision.AABB playerCollider = player.Collider;

			//// Resolve if already colliding
			//Collision.CollisionResult? result = TileMap.Collide(playerCollider, player.z);

			//if (result is Collision.CollisionResult alreadyColliding) {
			//	Console.WriteLine("Colliding: Resolve");
			//	player.Pos += alreadyColliding.resolution;
			//	playerCollider = player.Collider;
			//}

			// Do sweep
			(Vec2 offset, Vec2 newVelocity) = TileMap.MoveAndSlide(playerCollider, player.Velocity, out List<Collision.SweepResult> collisions);

			player.Pos += offset;
			player.Velocity = newVelocity;

			Vec2 gravityVec = new(0f, gravity);
			// player.grounded = collision is Collision.SweepResult hit && hit.normal.Dot(gravityVec) < 0f;
			player.grounded = collisions.Any(hit => {
				return hit.normal.Dot(gravityVec) < 0f;
			});
		}

		public void Render(RenderPass pass) {
			Backdrop.Render(pass, this);

			int minX = (int)MathF.Floor(pass.Camera!.Left / 16);
			int minY = (int)MathF.Floor(pass.Camera!.Top / 16);
			int maxX = (int)MathF.Ceiling(pass.Camera!.Right / 16);
			int maxY = (int)MathF.Ceiling(pass.Camera!.Bottom / 16);

			foreach (var (x, y, tile) in TileMap.Background.GetTilesInRange(minX, minY, maxX, maxY)) {
				Texture texture = TextureRegistry.GetTexture(tile.texture);
				pass.DrawTexture(texture, new(x * 16f, y * 16f));
			}

			foreach (var (x, y, tile) in TileMap.Foreground.GetTilesInRange(minX, minY, maxX, maxY)) {
				Texture texture = TextureRegistry.GetTexture(tile.texture);
				pass.DrawTexture(texture, new(x * 16f, y * 16f));
			}
		}

		public static void RegisterLevelTextures(RenderContext ctx) {
			Texture tree = Texture.LoadFromFile("res/textures/tree.png", ctx);
			TextureRegistry.Register(tree, "tree");
			TextureRegistry.Register(Texture.LoadFromFile("res/textures/cloud.png", ctx), "cloud");
		}
	}

	public class LevelHandle {
		public Level Current { get; private set; }

		public LevelHandle(Level level) {
			Current = level;
		}

		public void LoadNew(Level level) {
			Current = level;
		}
	}
}
