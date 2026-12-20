using System;
using System.Collections.Generic;
using System.Text;

namespace bario.Render {
	public class Camera {
		public Vec2 Position { get; set; }
		public Vec2 PreviousPosition { get; private set; }
		public Vec2 Size { get; }
		public float Zoom { get; set; } = 1.0f;

		public Camera(Vec2 position, Vec2 size) {
			Position = position;
			PreviousPosition = position;
			Size = size;
		}

		public void BeginFixedUpdate() {
			PreviousPosition = Position;
		}

		public Vec2 GetRenderPosition(float interpolation) {
			return PreviousPosition + (Position - PreviousPosition) * interpolation;
		}

		public void Update(Player player, LevelHandle level, double dt) {
			Vec2 goalPlayerScreen = Size / 2;
			Position = player.Pos - goalPlayerScreen + player.Size / 2;
		}

		public float Top { get { return Position.y; } }
		public float Bottom { get { return Position.y + Size.y; } }
		public float Left { get { return Position.x; } }
		public float Right { get { return Position.x + Size.x; } }

		public Vec2 WorldToView(Vec2 worldPos, Vec2? cameraPosition = null) {
			return (worldPos - (cameraPosition ?? Position)) * Zoom;
		}

		public Vec2 ViewToWorld(Vec2 viewPos, Vec2? cameraPosition = null) {
			return viewPos / Zoom + (cameraPosition ?? Position);
		}
	}
}
