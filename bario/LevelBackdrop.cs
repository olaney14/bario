using bario.Render;
using SDL3;
using System;
using System.Collections.Generic;
using System.Text;

namespace bario {
	public class LevelBackdrop {
		private SDL.Color backgroundFill;
		private string? backgroundTileTexture = null;
		private List<BackgroundProp> props = [];
		private int seed;

		private Random random;

		public void Render(RenderPass pass, Level level) {
			random = new Random(seed);

			pass.ClearColor(backgroundFill);
			DrawPropsInRange(pass);
		}

		private float SeededRandom(int seed) {
			uint x = (uint)seed;

			unchecked {
				x ^= x >> 16;
				x *= 0x85ebca6bu;
				x ^= x >> 13;
				x *= 0xc2b2ae35u;
				x ^= x >> 16;
			}

			return (float)(x / 4294967296.0);
		}

		private float SeededRandom(int seed, float min, float max) {
			float rand = SeededRandom(seed);
			return rand * (max - min) + min;
		}

		private void DrawPropsInRange(RenderPass pass) {
			foreach (BackgroundProp prop in props) {
				float start = MathF.Floor(pass.Camera!.Left / prop.frequency) * prop.frequency;
				float end = MathF.Ceiling(pass.Camera!.Right / prop.frequency) * prop.frequency;

				for (float x = start; x <= end; x += prop.frequency) {
					float y = MathF.Round(SeededRandom((int)x * 11, prop.yMin, prop.yMax));
					pass.DrawTexture(prop.texture, new(x, y));
				}
			}
		}

		public class BackgroundProp {
			internal Texture texture;
			internal SDL.FRect txRect;
			internal float yMin;
			internal float yMax;
			internal float parallax = 1;

			// Appears every `frequency` units
			internal int frequency;

			public BackgroundProp(string textureName, float y, int frequency) {
				Texture texture = TextureRegistry.GetTexture(textureName);
				this.texture = texture;
				this.yMin = y;
				this.yMax = y;
				this.frequency = frequency;
			}

			public BackgroundProp(string textureName, Vec2 txPos, Vec2 txSize, float y, int frequency) {
				Texture texture = TextureRegistry.GetTexture(textureName);
				this.texture = texture;
				this.txRect = RenderContext.CreateFRect(txPos.x, txPos.y, txSize.x, txSize.y);
				this.yMin = y;
				this.yMax = y;
				this.frequency = frequency;
			}

			public BackgroundProp WithParallax(float parallax) {
				this.parallax = parallax;
				return this;
			}

			public BackgroundProp WithRandomYOffset(float offset) {
				yMax += offset / 2.0f;
				yMin -= offset / 2.0f;
				return this;
			}
		}

		public class BackdropBuilder {
			private LevelBackdrop backdrop;

			public BackdropBuilder() {
				backdrop = new LevelBackdrop() {
					backgroundFill = Common.RGB(0, 0, 0),
					backgroundTileTexture = null,
					props = [],
					seed = 0
				};
			}

			public BackdropBuilder WithBackgroundFill(SDL.Color color) {
				backdrop.backgroundFill = color;
				return this;
			}

			public BackdropBuilder WithBackgroundTexture(string texture) {
				backdrop.backgroundTileTexture = texture;
				return this;
			}

			public BackdropBuilder WithProp(BackgroundProp prop) {
				backdrop.props.Add(prop);
				return this;
			}
			
			public LevelBackdrop Build() {
				backdrop.seed = Common.GetFastSeed(backdrop);
				backdrop.random = new Random(backdrop.seed);

				return backdrop;
			}
		}
	}
}
