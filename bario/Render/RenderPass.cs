using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using SDL3;

namespace bario.Render {
	public enum RenderSpace {
		World,
		Screen
	}

	public enum CommandBuffer {
		Standard,
		Clip
	}

	public class RenderPass(RenderSpace space, RenderViewport viewport, Camera? camera = null, Vec2? cameraPosition = null) {
		public RenderSpace Space { get; } = space;
		public RenderViewport Viewport { get; } = viewport;
		public Camera? Camera { get; } = camera;
		public Vec2? CameraPosition { get; } = cameraPosition;
		private CommandBuffer activeBuffer = CommandBuffer.Standard;
		private int insertClipAt = -1;

		private readonly List<IRenderCommand> commandBuffer = [];
		private RenderClippedCommand? clipBuffer = null;

		public Vec2 TransformPosition(Vec2 pos) {
			Vec2 viewPosition = pos;
			if (Space == RenderSpace.World && Camera != null) {
				viewPosition = Camera.WorldToView(pos, CameraPosition);
			}

			Vec2 physicalPosition = Viewport.ViewToPhysical(viewPosition);
			return new Vec2(
				MathF.Round(physicalPosition.x),
				MathF.Round(physicalPosition.y)
			);
		}

		public Vec2 TransformSize(Vec2 size) {
			float scale = Viewport.Scale;
			if (Space == RenderSpace.World && Camera != null) {
				scale *= Camera.Zoom;
			}

			Vec2 physicalSize = size * scale;
			return new Vec2(
				MathF.Round(physicalSize.x),
				MathF.Round(physicalSize.y)
			);
		}

		public Vec2 WindowToView(Vec2 pos) {
			return Viewport.WindowToView(pos);
		}

		public Vec2 WindowToWorld(Vec2 pos, Camera camera) {
			return camera.ViewToWorld(WindowToView(pos));
		}

		//public Vec2 InverseTransformPosition(Vec2 view) {
		//	if (Space == RenderSpace.World && Camera != null) {
		//		return Camera.ViewToWorld(view);
		//	}
		//	return view;
		//}

		private void AddToActiveBuffer(IRenderCommand command) {
			if (activeBuffer == CommandBuffer.Standard) {
				commandBuffer.Add(command);
			} else if (activeBuffer == CommandBuffer.Clip) {
				if (clipBuffer == null) {
					throw new InvalidOperationException("Cannot add to clip buffer when no clip buffer is active.");
				}
				clipBuffer.Value.AddCommand(command);
			}
		}

		public void DrawTexture(Texture texture, Vec2 pos) {
			AddToActiveBuffer(new DrawTextureCommand(
				texture, pos, new Vec2(texture.Width, texture.Height)
			));
		}

		public void DrawTexture(Texture texture, Vec2 pos, Vec2 size) {
			AddToActiveBuffer(new DrawTextureCommand(
				texture, pos, size
			));
		}

		public void DrawTexture(Texture texture, Vec2 pos, Vec2 size, Vec2 texPos, Vec2 texSize) {
			AddToActiveBuffer(new DrawTextureCommand(
				texture, pos, size, texPos, texSize
			));
		}

		public void DrawTextureFlipped(Texture texture, Vec2 pos, Vec2 size, bool flipH, bool flipV) {
			AddToActiveBuffer(new DrawRotatedTextureCommand(
				texture, pos, size, 0f, flipH, flipV
			));
		}

		// Texture sample size is matched to drawn size
		public void DrawTextureFlipped(Texture texture, Vec2 pos, Vec2 size, Vec2 texPos, bool flipH, bool flipV) {
			AddToActiveBuffer(new DrawRotatedTextureCommand(
				texture, pos, size, 0f, flipH, flipV, null, texPos, size
			));
		}

		public void DrawTextureFlipped(Texture texture, Vec2 pos, Vec2 size, Vec2 texPos, Vec2 texSize, bool flipH, bool flipV) {
			AddToActiveBuffer(new DrawRotatedTextureCommand(
				texture, pos, size, 0f, flipH, flipV, null, texPos, texSize
			));
		}

		public void DrawTextureRotated(Texture texture, Vec2 pos, Vec2 size, float angle) {
			AddToActiveBuffer(new DrawRotatedTextureCommand(
				texture, pos, size, angle, false, false
			));
		}

		public void DrawTextureRotated(Texture texture, Vec2 pos, Vec2 size, float angle, bool flipH, bool flipV) {
			AddToActiveBuffer(new DrawRotatedTextureCommand(
				texture, pos, size, angle, flipH, flipV
			));
		}

		public void DrawTextureRotated(Texture texture, Vec2 pos, Vec2 size, float angle, bool flipH, bool flipV, Vec2 rotCenter) {
			AddToActiveBuffer(new DrawRotatedTextureCommand(
				texture, pos, size, angle, flipH, flipV, rotCenter
			));
		}

		public void DrawRect(Vec2 pos, Vec2 size, SDL.Color color) {
			AddToActiveBuffer(new RectCommand(pos, size, color));
		}

		public void DrawFilledRect(Vec2 pos, Vec2 size, SDL.Color color) {
			AddToActiveBuffer(new RectCommand(pos, size, color, true));
		}

		public void BeginClip(Vec2 pos, Vec2 size) {
			if (activeBuffer == CommandBuffer.Clip) {
				throw new InvalidOperationException("Cannot begin a clip while already in a clip.");
			}
			activeBuffer = CommandBuffer.Clip;
			clipBuffer = new RenderClippedCommand((int)pos.x, (int)pos.y, (int)size.x, (int)size.y);
			insertClipAt = commandBuffer.Count;
		}

		public void EndClip() {
			if (activeBuffer != CommandBuffer.Clip || clipBuffer == null || insertClipAt == -1) {
				throw new InvalidOperationException("Cannot end a clip when not in a clip.");
			}
			activeBuffer = CommandBuffer.Standard;
			commandBuffer.Insert(insertClipAt, clipBuffer.Value);
			insertClipAt = -1;
			clipBuffer = null;
		}

		public void PauseClip() {
			if (activeBuffer != CommandBuffer.Clip || clipBuffer == null) {
				throw new InvalidOperationException("Cannot pause a clip when not in a clip.");
			}
			activeBuffer = CommandBuffer.Standard;
		}

		public void ResumeClip() {
			if (activeBuffer != CommandBuffer.Standard || clipBuffer == null) {
				throw new InvalidOperationException("Cannot resume a clip when not paused.");
			}
			activeBuffer = CommandBuffer.Clip;
		}

		public void ClearColor(SDL.Color color) {
			AddToActiveBuffer(new ClearColorCommand(color));
		}

		public List<IRenderCommand> GetCommandBuffer() {
			return commandBuffer;
		}
	}
}
