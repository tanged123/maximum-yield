using System;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// Makes a picture up to 3 pixels wider and higher so that it can be compressed: the Submarine Pack's hull paint is
    /// 4096 x 1365. Models and menus use textures by fractions of their size, so nothing moves.
    /// </summary>
    internal static class Stretch
    {
        /// <summary>For a readable texture. One that already fits, or has a format that isn't compressed, is left alone.</summary>
        public static void ToWholeBlocks(Texture2D texture)
        {
            int width = texture.width, height = texture.height;
            int newWidth = ImageLoads.Whole(width), newHeight = ImageLoads.Whole(height);
            if (newWidth == width && newHeight == height) return;
            int pixel = texture.format == TextureFormat.RGB24 ? 3 : texture.format == TextureFormat.RGBA32 || texture.format == TextureFormat.ARGB32
                || texture.format == TextureFormat.BGRA32 ? 4 : 0;
            if (pixel == 0) return;

            var source = new byte[width * height * pixel];
            NativeArray<byte>.Copy(texture.GetRawTextureData<byte>(), source, source.Length); // the full picture comes first
            byte[] stretched = Resize(source, width, height, newWidth, newHeight, pixel);
            bool mips = texture.mipmapCount > 1;
            if (!texture.Reinitialize(newWidth, newHeight, texture.graphicsFormat, mips)) throw new InvalidOperationException("the texture could not change size");
            NativeArray<byte>.Copy(stretched, texture.GetRawTextureData<byte>(), stretched.Length);
            texture.Apply(mips, false);
        }

        /// <summary>Each new pixel is mixed from the four nearest old ones.</summary>
        internal static byte[] Resize(byte[] source, int width, int height, int newWidth, int newHeight, int pixel)
        {
            var target = new byte[newWidth * newHeight * pixel];
            Parallel.For(0, newHeight, y =>
            {
                float fromY = Mathf.Clamp((y + 0.5f) * height / newHeight - 0.5f, 0f, height - 1);
                int top = (int)fromY, bottom = Math.Min(top + 1, height - 1);
                float down = fromY - top;
                for (int x = 0; x < newWidth; x++)
                {
                    float fromX = Mathf.Clamp((x + 0.5f) * width / newWidth - 0.5f, 0f, width - 1);
                    int left = (int)fromX, right = Math.Min(left + 1, width - 1);
                    float across = fromX - left;
                    for (int c = 0; c < pixel; c++)
                    {
                        float upper = Mix(source[(top * width + left) * pixel + c], source[(top * width + right) * pixel + c], across);
                        float lower = Mix(source[(bottom * width + left) * pixel + c], source[(bottom * width + right) * pixel + c], across);
                        target[(y * newWidth + x) * pixel + c] = (byte)(Mix(upper, lower, down) + 0.5f);
                    }
                }
            });
            return target;
        }

        private static float Mix(float a, float b, float share) => a + (b - a) * share;
    }
}
