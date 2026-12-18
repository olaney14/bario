using System;
using System.Collections.Generic;
using System.Text;

namespace bario.Render {
	public sealed class RenderViewport {
		public int X { get; }
		public int Y { get; }
		public int Scale { get; }
		public int Width { get; }
		public int Height { get; }
		public int LogicalWidth { get; }
		public int LogicalHeight { get; }

		public Vec2 ViewToPhysical(Vec2 viewPosition) {
			return new Vec2(
				X + viewPosition.x * Scale,
				Y + viewPosition.y * Scale
			);
		}

		public Vec2 WindowToView(Vec2 windowPosition) {
			return new Vec2(
				(windowPosition.x - X) / Scale,
				(windowPosition.y - Y) / Scale
			);
		}

		public RenderViewport(int x, int y, int scale, int width, int height, int logicalWidth, int logicalHeight) {
			X = x;
			Y = y;
			Scale = scale;
			Width = width;
			Height = height;
			LogicalWidth = logicalWidth;
			LogicalHeight = logicalHeight;
		}
	}
}
