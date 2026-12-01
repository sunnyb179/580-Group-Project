using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class DatamoshFovTests
{
    private const int Width = 96;
    private const int Height = 54;
    private Material material;
    private RenderTexture target;
    private Texture2D readback;
    private bool previousAsyncCompilation;
    private bool changedAsyncCompilation;

    [SetUp]
    public void SetUp()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("These tests require a graphics device to execute the production shader.");

        Shader shader = Shader.Find("Hidden/Datamoshing/RelativeMotion");
        Assert.That(shader, Is.Not.Null, "The production datamosh shader is missing.");
        Assert.That(shader.isSupported, Is.True, "The production datamosh shader is unsupported.");

        previousAsyncCompilation = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        changedAsyncCompilation = true;
        try
        {
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            target = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1
            };
            Assert.That(target.Create(), Is.True, "The GPU test render target could not be created.");
            readback = new Texture2D(Width, Height, TextureFormat.RGBA32, false, true)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
        }
        catch
        {
            TearDown();
            throw;
        }
    }

    [TearDown]
    public void TearDown()
    {
        if (readback != null) Object.DestroyImmediate(readback);
        if (target != null)
        {
            target.Release();
            Object.DestroyImmediate(target);
        }
        if (material != null) Object.DestroyImmediate(material);
        if (changedAsyncCompilation)
            ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
        changedAsyncCompilation = false;
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ZeroCoverageIsBlackEverywhere(bool inverted)
    {
        AssertUniform(RenderMask(0f, inverted), 0f);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void FullCoverageIsWhiteEverywhere(bool inverted)
    {
        AssertUniform(RenderMask(1f, inverted), 1f);
    }

    [Test]
    public void NormalCoverageProtectsTheCenterAndIncludesTheCorners()
    {
        Color[] pixels = RenderMask(0.5f, false);
        Assert.That(Pixel(pixels, Width / 2, Height / 2), Is.LessThan(0.02f));
        Assert.That(Pixel(pixels, 0, 0), Is.GreaterThan(0.98f));
        Assert.That(Pixel(pixels, Width - 1, Height - 1), Is.GreaterThan(0.98f));
    }

    [Test]
    public void InvertedCoverageIncludesTheCenterAndProtectsTheCorners()
    {
        Color[] pixels = RenderMask(0.5f, true);
        Assert.That(Pixel(pixels, Width / 2, Height / 2), Is.GreaterThan(0.98f));
        Assert.That(Pixel(pixels, 0, 0), Is.LessThan(0.02f));
        Assert.That(Pixel(pixels, Width - 1, Height - 1), Is.LessThan(0.02f));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void IncreasingCoverageNeverRemovesAnIncludedPixel(bool inverted)
    {
        Color[] previous = RenderMask(0f, inverted);
        foreach (float coverage in new[] { 0.2f, 0.4f, 0.6f, 0.8f, 1f })
        {
            Color[] current = RenderMask(coverage, inverted);
            float largestDecrease = 0f;
            for (int index = 0; index < current.Length; index++)
                largestDecrease = Mathf.Max(largestDecrease, previous[index].r - current[index].r);
            Assert.That(largestDecrease, Is.LessThanOrEqualTo(1f / 255f),
                "Increasing coverage reduced the GPU mask at coverage " + coverage);
            previous = current;
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void EqualPixelRadiiMatchInsideTheSoftEdgeOnAWideTarget(bool inverted)
    {
        int centerX = Width / 2;
        int centerY = Height / 2;
        const int pixelRadius = 20;
        float lowerCoverage = 0f;
        float upperCoverage = 1f;

        for (int iteration = 0; iteration < 11; iteration++)
        {
            float coverage = (lowerCoverage + upperCoverage) * 0.5f;
            float horizontal = Pixel(RenderMask(coverage, inverted), centerX + pixelRadius, centerY);
            if (horizontal < 0.5f)
                lowerCoverage = coverage;
            else
                upperCoverage = coverage;
        }

        Color[] pixels = RenderMask((lowerCoverage + upperCoverage) * 0.5f, inverted);
        float horizontalValue = Pixel(pixels, centerX + pixelRadius, centerY);
        float verticalValue = Pixel(pixels, centerX, centerY + pixelRadius);
        Assert.That(horizontalValue, Is.InRange(0.4f, 0.6f), "The measured point must lie inside the feather.");
        Assert.That(verticalValue, Is.EqualTo(horizontalValue).Within(0.025f),
            "Equal pixel distances must produce equal coverage; the mask must not stretch with aspect ratio.");
    }

    [TestCase(0.65f, false)]
    [TestCase(0.35f, true)]
    public void GradientChangesDoNotMoveTheHalfCoverageContour(float coverage, bool inverted)
    {
        float narrowBoundary = FindHalfCoverageBoundary(RenderMask(coverage, inverted, 0.1f));
        float wideBoundary = FindHalfCoverageBoundary(RenderMask(coverage, inverted, 0.8f));

        Assert.That(wideBoundary, Is.EqualTo(narrowBoundary).Within(0.45f),
            "Gradient should soften the edge without changing its 50% coverage position.");
    }

    [Test]
    public void ZeroGradientProducesOnlyFullyIncludedOrExcludedPixels()
    {
        foreach (bool inverted in new[] { false, true })
        {
            Color[] pixels = RenderMask(0.5f, inverted, 0f);
            int partialPixels = 0;
            foreach (Color pixel in pixels)
            {
                if (!(pixel.r <= 1f / 255f || pixel.r >= 254f / 255f))
                    partialPixels++;
            }
            Assert.That(partialPixels, Is.Zero, "Zero gradient must create a hard edge, including when inverted.");
        }
    }

    [Test]
    public void IncreasingGradientAddsPartiallyCoveredPixels()
    {
        foreach (bool inverted in new[] { false, true })
        {
            int narrowCount = CountPartialPixels(RenderMask(0.5f, inverted, 0.1f));
            int wideCount = CountPartialPixels(RenderMask(0.5f, inverted, 0.8f));

            Assert.That(narrowCount, Is.GreaterThan(0), "The narrow gradient should still have a visible soft edge.");
            Assert.That(wideCount, Is.GreaterThan(narrowCount),
                "A larger gradient should cover more pixels with intermediate mask values.");
        }
    }

    [Test]
    public void MaximumGradientPreservesExplicitCoverageEndpoints()
    {
        foreach (bool inverted in new[] { false, true })
        {
            AssertUniform(RenderMask(0f, inverted, 1f), 0f);
            AssertUniform(RenderMask(1f, inverted, 1f), 1f);
        }
    }

    private Color[] RenderMask(float coverage, bool inverted, float gradient = 0.1f)
    {
        var properties = new MaterialPropertyBlock();
        properties.SetVector("_DatamoshFov", new Vector4(coverage, inverted ? 1f : 0f, gradient, 0f));
        properties.SetVector("_DatamoshSettings0", new Vector4(2f, 0f, 1f / 60f, (float)Width / Height));
        properties.SetVector("_DatamoshSettings3", new Vector4(0f, 7f, 0f, 0f));
        properties.SetVector("_BlitScaleBias", new Vector4(1f, 1f, 0f, 0f));
        RenderTexture previousActive = RenderTexture.active;
        var commands = new CommandBuffer { name = "Datamosh FOV GPU Test" };
        try
        {
            commands.SetRenderTarget(target);
            commands.SetViewport(new Rect(0f, 0f, Width, Height));
            commands.ClearRenderTarget(false, true, Color.magenta);
            commands.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3, 1, properties);
            Graphics.ExecuteCommandBuffer(commands);
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
            return readback.GetPixels();
        }
        finally
        {
            RenderTexture.active = previousActive;
            commands.Release();
        }
    }

    private static float Pixel(Color[] pixels, int x, int y)
    {
        return pixels[y * Width + x].r;
    }

    private static float FindHalfCoverageBoundary(Color[] pixels)
    {
        int row = Height / 2;
        for (int x = Width / 2; x < Width - 1; x++)
        {
            float left = Pixel(pixels, x, row);
            float right = Pixel(pixels, x + 1, row);
            if ((left <= 0.5f && right >= 0.5f || left >= 0.5f && right <= 0.5f) &&
                Mathf.Abs(right - left) > 0.00001f)
                return x + (0.5f - left) / (right - left);
        }
        Assert.Fail("The GPU mask must cross 50% coverage on the right half of the center row.");
        return float.NaN;
    }

    private static int CountPartialPixels(Color[] pixels)
    {
        int count = 0;
        foreach (Color pixel in pixels)
        {
            if (pixel.r > 0.02f && pixel.r < 0.98f)
                count++;
        }
        return count;
    }

    private static void AssertUniform(Color[] pixels, float expected)
    {
        float largestError = 0f;
        foreach (Color pixel in pixels)
        {
            largestError = Mathf.Max(largestError, Mathf.Abs(pixel.r - expected));
            largestError = Mathf.Max(largestError, Mathf.Abs(pixel.g - expected));
            largestError = Mathf.Max(largestError, Mathf.Abs(pixel.b - expected));
        }
        Assert.That(largestError, Is.LessThanOrEqualTo(1f / 255f));
    }
}
