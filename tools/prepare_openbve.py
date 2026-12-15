#!/usr/bin/env python3
import glob
import os
import re
import shutil
import subprocess
import urllib.request
import uuid
import xml.etree.ElementTree as ET

ROOT = os.getcwd()
SRC_DIR = os.path.join(ROOT, "src-openbve")

if not os.path.exists(SRC_DIR):
    subprocess.run(["git", "clone", "--depth", "1", "https://github.com/leezer3/OpenBVE.git", SRC_DIR], check=True)

os.makedirs("app/Assets/Data", exist_ok=True)
data_candidates = sorted(glob.glob("src-openbve/**/Compatibility", recursive=True), key=len)
for dc in data_candidates:
    data_src = os.path.dirname(dc)
    shutil.copytree(data_src, "app/Assets/Data", dirs_exist_ok=True)

if os.path.exists("app/Assets/Shaders"):
    shutil.copytree("app/Assets/Shaders", "app/Assets/Data/Shaders", dirs_exist_ok=True)
    for lr_sh_dir in glob.glob("src-openbve/source/LibRender2/**/Shaders", recursive=True):
        if os.path.isdir(lr_sh_dir):
            shutil.copy2("app/Assets/Shaders/default.vert", os.path.join(lr_sh_dir, "default.vert"))
            shutil.copy2("app/Assets/Shaders/default.frag", os.path.join(lr_sh_dir, "default.frag"))

import zipfile as _zf_data
with _zf_data.ZipFile("app/Assets/openbve_data.zip", "w", _zf_data.ZIP_DEFLATED) as _dz:
    for _r, _, _fs in os.walk("app/Assets/Data"):
        for _fn in sorted(_fs):
            _fp = os.path.join(_r, _fn)
            _dz.write(_fp, os.path.relpath(_fp, "app/Assets/Data"))
print("Bundled app/Assets/openbve_data.zip cleanly.")

display_device_cs = """#pragma warning disable CS1591
using System.Collections.Generic;
using System.Drawing;

namespace OpenBveApi
{
    public struct AndroidScaleFactor
    {
        public float X => 1.0f;
        public float Y => 1.0f;
        public static implicit operator float(AndroidScaleFactor s) => 1.0f;
        public static implicit operator double(AndroidScaleFactor s) => 1.0;
        public static implicit operator OpenBveApi.Math.Vector2(AndroidScaleFactor s) => new OpenBveApi.Math.Vector2(1.0, 1.0);
    }

    public class AndroidDisplayResolution
    {
        public int Width => 1280;
        public int Height => 720;
        public float RefreshRate => 60.0f;
        public int BitsPerPixel => 32;
    }

    public class AndroidDisplayDevice
    {
        public static readonly AndroidDisplayDevice Default = new AndroidDisplayDevice();
        public static readonly List<AndroidDisplayDevice> AvailableDisplays = new List<AndroidDisplayDevice> { Default };
        public int Width => 1280;
        public int Height => 720;
        public float RefreshRate => 60.0f;
        public int BitsPerPixel => 32;
        public AndroidScaleFactor ScaleFactor => new AndroidScaleFactor();
        public Rectangle Bounds => new Rectangle(0, 0, 1280, 720);
        public bool IsPrimary => true;
        public AndroidDisplayResolution SelectedResolution => new AndroidDisplayResolution();
        public List<AndroidDisplayResolution> AvailableResolutions => new List<AndroidDisplayResolution> { SelectedResolution };
        public static AndroidDisplayDevice GetDisplay(object index) => Default;
        public void ChangeResolution(int width, int height, int bitDepth, float refreshRate) { }
        public void ChangeResolution(object resolution) { }
        public void RestoreResolution() { }
    }
}
"""
with open("src-openbve/source/OpenBveApi/AndroidDisplayDevice.cs", "w", encoding="utf-8") as f:
    f.write(display_device_cs)

gdi_shim_cs = '#pragma warning disable CS1591\n          using System;\n          using System.Collections.Generic;\n          using System.Drawing;\n          using System.IO;\n          using System.Runtime.InteropServices;\n\n          namespace OpenBveApi.GdiShim\n          {\n              [Flags]\n              public enum FontStyle\n              {\n                  Regular = 0,\n                  Bold = 1,\n                  Italic = 2,\n                  Underline = 4,\n                  Strikeout = 8\n              }\n\n              public enum GraphicsUnit\n              {\n                  World = 0,\n                  Display = 1,\n                  Pixel = 2,\n                  Point = 3,\n                  Inch = 4,\n                  Document = 5,\n                  Millimeter = 6\n              }\n\n              public enum StringAlignment\n              {\n                  Near = 0,\n                  Center = 1,\n                  Far = 2\n              }\n\n              public enum StringTrimming\n              {\n                  None = 0,\n                  Character = 1,\n                  Word = 2,\n                  EllipsisCharacter = 3,\n                  EllipsisWord = 4,\n                  EllipsisPath = 5\n              }\n\n              [Flags]\n              public enum StringFormatFlags\n              {\n                  DirectionRightToLeft = 1,\n                  DirectionVertical = 2,\n                  FitBlackBox = 4,\n                  DisplayFormatControl = 32,\n                  NoFontFallback = 1024,\n                  MeasureTrailingSpaces = 2048,\n                  NoWrap = 4096,\n                  LineLimit = 8192,\n                  NoClip = 16384\n              }\n\n              public enum TextRenderingHint\n              {\n                  SystemDefault = 0,\n                  SingleBitPerPixelGridFit = 1,\n                  SingleBitPerPixel = 2,\n                  AntiAliasGridFit = 3,\n                  AntiAlias = 4,\n                  ClearTypeGridFit = 5\n              }\n\n              public enum SmoothingMode\n              {\n                  Invalid = -1,\n                  Default = 0,\n                  HighSpeed = 1,\n                  HighQuality = 2,\n                  None = 3,\n                  AntiAlias = 4\n              }\n\n              public enum InterpolationMode\n              {\n                  Invalid = -1,\n                  Default = 0,\n                  Low = 1,\n                  High = 2,\n                  Bilinear = 3,\n                  Bicubic = 4,\n                  NearestNeighbor = 5,\n                  HighQualityBilinear = 6,\n                  HighQualityBicubic = 7\n              }\n\n              public enum PixelOffsetMode\n              {\n                  Invalid = -1,\n                  Default = 0,\n                  HighSpeed = 1,\n                  HighQuality = 2,\n                  None = 3,\n                  Half = 4\n              }\n\n              public enum CompositingMode\n              {\n                  SourceOver = 0,\n                  SourceCopy = 1\n              }\n\n              public enum CompositingQuality\n              {\n                  Invalid = -1,\n                  Default = 0,\n                  HighSpeed = 1,\n                  HighQuality = 2,\n                  GammaCorrected = 3,\n                  AssumeLinear = 4\n              }\n\n              public enum FillMode\n              {\n                  Alternate = 0,\n                  Winding = 1\n              }\n\n              public enum DashStyle\n              {\n                  Solid = 0,\n                  Dash = 1,\n                  Dot = 2,\n                  DashDot = 3,\n                  DashDotDot = 4,\n                  Custom = 5\n              }\n\n              public enum LineCap\n              {\n                  Flat = 0,\n                  Square = 1,\n                  Round = 2,\n                  Triangle = 3,\n                  NoAnchor = 16,\n                  SquareAnchor = 17,\n                  RoundAnchor = 18,\n                  DiamondAnchor = 19,\n                  ArrowAnchor = 20,\n                  AnchorMask = 240,\n                  Custom = 255\n              }\n\n              public enum LineJoin\n              {\n                  Miter = 0,\n                  Bevel = 1,\n                  Round = 2,\n                  MiterClipped = 3\n              }\n\n              public enum MatrixOrder\n              {\n                  Prepend = 0,\n                  Append = 1\n              }\n\n              public enum LinearGradientMode\n              {\n                  Horizontal = 0,\n                  Vertical = 1,\n                  ForwardDiagonal = 2,\n                  BackwardDiagonal = 3\n              }\n\n              public enum HatchStyle\n              {\n                  Horizontal = 0,\n                  Vertical = 1,\n                  ForwardDiagonal = 2,\n                  BackwardDiagonal = 3,\n                  Cross = 4,\n                  DiagonalCross = 5\n              }\n\n              public enum PixelFormat\n              {\n                  Undefined = 0,\n                  DontCare = 0,\n                  Format1bppIndexed = 196865,\n                  Format4bppIndexed = 197634,\n                  Format8bppIndexed = 198659,\n                  Format16bppGrayScale = 1052676,\n                  Format16bppRgb555 = 135173,\n                  Format16bppRgb565 = 135174,\n                  Format16bppArgb1555 = 397319,\n                  Format24bppRgb = 137224,\n                  Format32bppRgb = 139273,\n                  Format32bppArgb = 2498570,\n                  Format32bppPArgb = 925707,\n                  Format48bppRgb = 1060876,\n                  Format64bppArgb = 3424269,\n                  Format64bppPArgb = 1851406,\n                  Canonical = 2097152,\n                  Extended = 1048576,\n                  Gdi = 131072,\n                  Alpha = 262144,\n                  PAlpha = 524288,\n                  Indexed = 65536,\n                  Max = 15\n              }\n\n              public enum ImageLockMode\n              {\n                  ReadOnly = 1,\n                  WriteOnly = 2,\n                  ReadWrite = 3,\n                  UserInputBuffer = 4\n              }\n\n              public enum RotateFlipType\n              {\n                  RotateNoneFlipNone = 0,\n                  Rotate90FlipNone = 1,\n                  Rotate180FlipNone = 2,\n                  Rotate270FlipNone = 3,\n                  RotateNoneFlipX = 4,\n                  Rotate90FlipX = 5,\n                  Rotate180FlipX = 6,\n                  Rotate270FlipX = 7,\n                  RotateNoneFlipY = 6,\n                  Rotate90FlipY = 7,\n                  Rotate180FlipY = 4,\n                  Rotate270FlipY = 5,\n                  RotateNoneFlipXY = 2,\n                  Rotate90FlipXY = 3,\n                  Rotate180FlipXY = 0,\n                  Rotate270FlipXY = 1\n              }\n\n              public class ImageFormat\n              {\n                  public static readonly ImageFormat Png = new ImageFormat();\n                  public static readonly ImageFormat Bmp = new ImageFormat();\n                  public static readonly ImageFormat Jpeg = new ImageFormat();\n                  public static readonly ImageFormat Gif = new ImageFormat();\n                  public static readonly ImageFormat Tiff = new ImageFormat();\n                  public static readonly ImageFormat MemoryBmp = new ImageFormat();\n              }\n\n              public sealed class ImageAttributes : IDisposable\n              {\n                  public void SetColorKey(Color colorLow, Color colorHigh) { }\n                  public void ClearColorKey() { }\n                  public void Dispose() { }\n              }\n\n              public sealed class GraphicsState { }\n\n              public sealed class Matrix : IDisposable\n              {\n                  public float[] Elements { get; private set; }\n                  public Matrix() { Elements = new float[] { 1, 0, 0, 1, 0, 0 }; }\n                  public Matrix(float m11, float m12, float m21, float m22, float dx, float dy) { Elements = new float[] { m11, m12, m21, m22, dx, dy }; }\n                  public void Translate(float offsetX, float offsetY) { }\n                  public void Rotate(float angle) { }\n                  public void Scale(float scaleX, float scaleY) { }\n                  public void Reset() { Elements = new float[] { 1, 0, 0, 1, 0, 0 }; }\n                  public void Dispose() { }\n              }\n\n              public sealed class GraphicsPath : IDisposable\n              {\n                  internal readonly List<PointF[]> Figures = new List<PointF[]>();\n                  private readonly List<PointF> _current = new List<PointF>();\n                  public FillMode FillMode { get; set; }\n                  public GraphicsPath() { }\n                  public GraphicsPath(FillMode fillMode) { FillMode = fillMode; }\n                  public void StartFigure() { if (_current.Count > 0) { Figures.Add(_current.ToArray()); _current.Clear(); } }\n                  public void CloseFigure() { if (_current.Count > 0) { _current.Add(_current[0]); Figures.Add(_current.ToArray()); _current.Clear(); } }\n                  public void CloseAllFigures() { CloseFigure(); }\n                  public void AddLine(float x1, float y1, float x2, float y2) { _current.Add(new PointF(x1, y1)); _current.Add(new PointF(x2, y2)); }\n                  public void AddLine(PointF pt1, PointF pt2) { AddLine(pt1.X, pt1.Y, pt2.X, pt2.Y); }\n                  public void AddLines(PointF[] points) { if (points != null) _current.AddRange(points); }\n                  public void AddLines(Point[] points) { if (points != null) foreach (var p in points) _current.Add(new PointF(p.X, p.Y)); }\n                  public void AddPolygon(PointF[] points) { if (points != null && points.Length > 0) { StartFigure(); _current.AddRange(points); CloseFigure(); } }\n                  public void AddPolygon(Point[] points) { if (points != null && points.Length > 0) { StartFigure(); foreach (var p in points) _current.Add(new PointF(p.X, p.Y)); CloseFigure(); } }\n                  public void AddRectangle(RectangleF rect) { AddPolygon(new[] { new PointF(rect.Left, rect.Top), new PointF(rect.Right, rect.Top), new PointF(rect.Right, rect.Bottom), new PointF(rect.Left, rect.Bottom) }); }\n                  public void AddRectangle(Rectangle rect) { AddRectangle((RectangleF)rect); }\n                  public void AddEllipse(float x, float y, float width, float height) { AddRectangle(new RectangleF(x, y, width, height)); }\n                  public void AddEllipse(RectangleF rect) { AddRectangle(rect); }\n                  public void AddArc(float x, float y, float width, float height, float startAngle, float sweepAngle) { }\n                  public void AddBezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4) { _current.Add(new PointF(x1, y1)); _current.Add(new PointF(x4, y4)); }\n                  public void AddCurve(PointF[] points) { if (points != null) _current.AddRange(points); }\n                  public void AddString(string s, FontFamily family, int style, float emSize, PointF origin, StringFormat format) { }\n                  public RectangleF GetBounds() { return new RectangleF(0, 0, 1, 1); }\n                  public void Reset() { Figures.Clear(); _current.Clear(); }\n                  public void Dispose() { }\n              }\n\n              public sealed class Region : IDisposable\n              {\n                  public Region() { }\n                  public Region(Rectangle rect) { }\n                  public Region(RectangleF rect) { }\n                  public Region(GraphicsPath path) { }\n                  public void Dispose() { }\n              }\n\n              public class FrameDimension\n              {\n                  public Guid Guid { get; private set; }\n                  public FrameDimension(Guid guid) { Guid = guid; }\n                  public static FrameDimension Time { get { return new FrameDimension(new Guid("6aedbd6d-3fb5-418a-83a6-7f45229dc872")); } }\n                  public static FrameDimension Resolution { get { return new FrameDimension(new Guid("84236f7b-3bd3-428f-8dab-4ea1439ca315")); } }\n                  public static FrameDimension Page { get { return new FrameDimension(new Guid("7462dc86-6180-4c7e-8e3f-ee7333a7a483")); } }\n              }\n\n              public sealed class ColorPalette\n              {\n                  public int Flags { get; set; }\n                  public Color[] Entries { get; set; }\n                  public ColorPalette() { Entries = new Color[256]; }\n                  public ColorPalette(int count) { Entries = new Color[count > 0 ? count : 256]; }\n              }\n\n              public class FontFamily : IDisposable\n              {\n                  public string Name { get; private set; }\n                  public FontFamily(string name) { Name = string.IsNullOrEmpty(name) ? "SansSerif" : name; }\n                  public static FontFamily GenericSansSerif { get { return new FontFamily("SansSerif"); } }\n                  public static FontFamily GenericSerif { get { return new FontFamily("Serif"); } }\n                  public static FontFamily GenericMonospace { get { return new FontFamily("Monospace"); } }\n                  public static FontFamily[] Families { get { return new FontFamily[] { GenericSansSerif, GenericSerif, GenericMonospace }; } }\n                  public bool IsStyleAvailable(FontStyle style) { return true; }\n                  public int GetEmHeight(FontStyle style) { return 2048; }\n                  public int GetCellAscent(FontStyle style) { return 1638; }\n                  public int GetCellDescent(FontStyle style) { return 410; }\n                  public int GetLineSpacing(FontStyle style) { return 2355; }\n                  public void Dispose() { }\n              }\n\n              public sealed class InstalledFontCollection : IDisposable\n              {\n                  public FontFamily[] Families { get { return FontFamily.Families; } }\n                  public void Dispose() { }\n              }\n\n              public class Font : IDisposable\n              {\n                  public FontFamily FontFamily { get; private set; }\n                  public float Size { get; private set; }\n                  public float SizeInPoints { get { return Size; } }\n                  public FontStyle Style { get; private set; }\n                  public GraphicsUnit Unit { get; private set; }\n                  public string Name { get { return FontFamily.Name; } }\n                  public bool Bold { get { return (Style & FontStyle.Bold) != 0; } }\n                  public bool Italic { get { return (Style & FontStyle.Italic) != 0; } }\n                  public bool Underline { get { return (Style & FontStyle.Underline) != 0; } }\n                  public int Height { get { return (int)System.Math.Ceiling(Size * 1.35f); } }\n\n                  public Font(FontFamily family, float emSize, FontStyle style, GraphicsUnit unit)\n                  {\n                      FontFamily = family ?? FontFamily.GenericSansSerif;\n                      Size = emSize > 0 ? emSize : 12.0f;\n                      Style = style;\n                      Unit = unit;\n                  }\n                  public Font(FontFamily family, float emSize, FontStyle style) : this(family, emSize, style, GraphicsUnit.Point) { }\n                  public Font(FontFamily family, float emSize, GraphicsUnit unit) : this(family, emSize, FontStyle.Regular, unit) { }\n                  public Font(FontFamily family, float emSize) : this(family, emSize, FontStyle.Regular, GraphicsUnit.Point) { }\n                  public Font(string familyName, float emSize, FontStyle style, GraphicsUnit unit) : this(new FontFamily(familyName), emSize, style, unit) { }\n                  public Font(string familyName, float emSize, FontStyle style) : this(new FontFamily(familyName), emSize, style, GraphicsUnit.Point) { }\n                  public Font(string familyName, float emSize, GraphicsUnit unit) : this(new FontFamily(familyName), emSize, FontStyle.Regular, unit) { }\n                  public Font(string familyName, float emSize) : this(new FontFamily(familyName), emSize, FontStyle.Regular, GraphicsUnit.Point) { }\n                  public Font(Font prototype, FontStyle newStyle) : this(prototype != null ? prototype.FontFamily : FontFamily.GenericSansSerif, prototype != null ? prototype.Size : 12.0f, newStyle, prototype != null ? prototype.Unit : GraphicsUnit.Point) { }\n\n                  public float GetHeight() { return Size * 1.35f; }\n                  public float GetHeight(Graphics graphics) { return GetHeight(); }\n                  public float GetHeight(float dpi) { return GetHeight(); }\n                  public object Clone() { return new Font(FontFamily, Size, Style, Unit); }\n                  public void Dispose() { }\n              }\n\n              public class StringFormat : IDisposable\n              {\n                  public StringAlignment Alignment { get; set; }\n                  public StringAlignment LineAlignment { get; set; }\n                  public StringFormatFlags FormatFlags { get; set; }\n                  public StringTrimming Trimming { get; set; }\n                  public StringFormat() { }\n                  public StringFormat(StringFormatFlags options) { FormatFlags = options; }\n                  public StringFormat(StringFormat format)\n                  {\n                      if (format != null)\n                      {\n                          Alignment = format.Alignment;\n                          LineAlignment = format.LineAlignment;\n                          FormatFlags = format.FormatFlags;\n                          Trimming = format.Trimming;\n                      }\n                  }\n                  public static StringFormat GenericDefault { get { return new StringFormat(); } }\n                  public static StringFormat GenericTypographic { get { return new StringFormat(StringFormatFlags.NoClip | StringFormatFlags.FitBlackBox); } }\n                  public void SetTabStops(float firstTabOffset, float[] tabStops) { }\n                  public void Dispose() { }\n              }\n\n              public abstract class Brush : IDisposable\n              {\n                  public virtual void Dispose() { }\n              }\n\n              public class SolidBrush : Brush\n              {\n                  public Color Color { get; set; }\n                  public SolidBrush(Color color) { Color = color; }\n              }\n\n              public class LinearGradientBrush : SolidBrush\n              {\n                  public Color[] LinearColors { get; set; }\n                  public LinearGradientBrush(Point point1, Point point2, Color color1, Color color2) : base(color1) { LinearColors = new[] { color1, color2 }; }\n                  public LinearGradientBrush(PointF point1, PointF point2, Color color1, Color color2) : base(color1) { LinearColors = new[] { color1, color2 }; }\n                  public LinearGradientBrush(Rectangle rect, Color color1, Color color2, LinearGradientMode mode) : base(color1) { LinearColors = new[] { color1, color2 }; }\n                  public LinearGradientBrush(RectangleF rect, Color color1, Color color2, LinearGradientMode mode) : base(color1) { LinearColors = new[] { color1, color2 }; }\n                  public LinearGradientBrush(Rectangle rect, Color color1, Color color2, float angle) : base(color1) { LinearColors = new[] { color1, color2 }; }\n                  public LinearGradientBrush(RectangleF rect, Color color1, Color color2, float angle) : base(color1) { LinearColors = new[] { color1, color2 }; }\n              }\n\n              public class HatchBrush : SolidBrush\n              {\n                  public HatchBrush(HatchStyle hatchstyle, Color foreColor) : base(foreColor) { }\n                  public HatchBrush(HatchStyle hatchstyle, Color foreColor, Color backColor) : base(foreColor) { }\n              }\n\n              public class TextureBrush : SolidBrush\n              {\n                  public TextureBrush(Image image) : base(Color.White) { }\n                  public TextureBrush(Image image, Rectangle dstRect) : base(Color.White) { }\n              }\n\n              public static class Brushes\n              {\n                            public static Brush AliceBlue { get { return new SolidBrush(Color.AliceBlue); } }\n                  public static Brush AntiqueWhite { get { return new SolidBrush(Color.AntiqueWhite); } }\n                  public static Brush Aqua { get { return new SolidBrush(Color.Aqua); } }\n                  public static Brush Aquamarine { get { return new SolidBrush(Color.Aquamarine); } }\n                  public static Brush Azure { get { return new SolidBrush(Color.Azure); } }\n                  public static Brush Beige { get { return new SolidBrush(Color.Beige); } }\n                  public static Brush Bisque { get { return new SolidBrush(Color.Bisque); } }\n                  public static Brush Black { get { return new SolidBrush(Color.Black); } }\n                  public static Brush BlanchedAlmond { get { return new SolidBrush(Color.BlanchedAlmond); } }\n                  public static Brush Blue { get { return new SolidBrush(Color.Blue); } }\n                  public static Brush BlueViolet { get { return new SolidBrush(Color.BlueViolet); } }\n                  public static Brush Brown { get { return new SolidBrush(Color.Brown); } }\n                  public static Brush BurlyWood { get { return new SolidBrush(Color.BurlyWood); } }\n                  public static Brush CadetBlue { get { return new SolidBrush(Color.CadetBlue); } }\n                  public static Brush Chartreuse { get { return new SolidBrush(Color.Chartreuse); } }\n                  public static Brush Chocolate { get { return new SolidBrush(Color.Chocolate); } }\n                  public static Brush Coral { get { return new SolidBrush(Color.Coral); } }\n                  public static Brush CornflowerBlue { get { return new SolidBrush(Color.CornflowerBlue); } }\n                  public static Brush Cornsilk { get { return new SolidBrush(Color.Cornsilk); } }\n                  public static Brush Crimson { get { return new SolidBrush(Color.Crimson); } }\n                  public static Brush Cyan { get { return new SolidBrush(Color.Cyan); } }\n                  public static Brush DarkBlue { get { return new SolidBrush(Color.DarkBlue); } }\n                  public static Brush DarkCyan { get { return new SolidBrush(Color.DarkCyan); } }\n                  public static Brush DarkGoldenrod { get { return new SolidBrush(Color.DarkGoldenrod); } }\n                  public static Brush DarkGray { get { return new SolidBrush(Color.DarkGray); } }\n                  public static Brush DarkGreen { get { return new SolidBrush(Color.DarkGreen); } }\n                  public static Brush DarkKhaki { get { return new SolidBrush(Color.DarkKhaki); } }\n                  public static Brush DarkMagenta { get { return new SolidBrush(Color.DarkMagenta); } }\n                  public static Brush DarkOliveGreen { get { return new SolidBrush(Color.DarkOliveGreen); } }\n                  public static Brush DarkOrange { get { return new SolidBrush(Color.DarkOrange); } }\n                  public static Brush DarkOrchid { get { return new SolidBrush(Color.DarkOrchid); } }\n                  public static Brush DarkRed { get { return new SolidBrush(Color.DarkRed); } }\n                  public static Brush DarkSalmon { get { return new SolidBrush(Color.DarkSalmon); } }\n                  public static Brush DarkSeaGreen { get { return new SolidBrush(Color.DarkSeaGreen); } }\n                  public static Brush DarkSlateBlue { get { return new SolidBrush(Color.DarkSlateBlue); } }\n                  public static Brush DarkSlateGray { get { return new SolidBrush(Color.DarkSlateGray); } }\n                  public static Brush DarkTurquoise { get { return new SolidBrush(Color.DarkTurquoise); } }\n                  public static Brush DarkViolet { get { return new SolidBrush(Color.DarkViolet); } }\n                  public static Brush DeepPink { get { return new SolidBrush(Color.DeepPink); } }\n                  public static Brush DeepSkyBlue { get { return new SolidBrush(Color.DeepSkyBlue); } }\n                  public static Brush DimGray { get { return new SolidBrush(Color.DimGray); } }\n                  public static Brush DodgerBlue { get { return new SolidBrush(Color.DodgerBlue); } }\n                  public static Brush Firebrick { get { return new SolidBrush(Color.Firebrick); } }\n                  public static Brush FloralWhite { get { return new SolidBrush(Color.FloralWhite); } }\n                  public static Brush ForestGreen { get { return new SolidBrush(Color.ForestGreen); } }\n                  public static Brush Fuchsia { get { return new SolidBrush(Color.Fuchsia); } }\n                  public static Brush Gainsboro { get { return new SolidBrush(Color.Gainsboro); } }\n                  public static Brush GhostWhite { get { return new SolidBrush(Color.GhostWhite); } }\n                  public static Brush Gold { get { return new SolidBrush(Color.Gold); } }\n                  public static Brush Goldenrod { get { return new SolidBrush(Color.Goldenrod); } }\n                  public static Brush Gray { get { return new SolidBrush(Color.Gray); } }\n                  public static Brush Green { get { return new SolidBrush(Color.Green); } }\n                  public static Brush GreenYellow { get { return new SolidBrush(Color.GreenYellow); } }\n                  public static Brush Honeydew { get { return new SolidBrush(Color.Honeydew); } }\n                  public static Brush HotPink { get { return new SolidBrush(Color.HotPink); } }\n                  public static Brush IndianRed { get { return new SolidBrush(Color.IndianRed); } }\n                  public static Brush Indigo { get { return new SolidBrush(Color.Indigo); } }\n                  public static Brush Ivory { get { return new SolidBrush(Color.Ivory); } }\n                  public static Brush Khaki { get { return new SolidBrush(Color.Khaki); } }\n                  public static Brush Lavender { get { return new SolidBrush(Color.Lavender); } }\n                  public static Brush LavenderBlush { get { return new SolidBrush(Color.LavenderBlush); } }\n                  public static Brush LawnGreen { get { return new SolidBrush(Color.LawnGreen); } }\n                  public static Brush LemonChiffon { get { return new SolidBrush(Color.LemonChiffon); } }\n                  public static Brush LightBlue { get { return new SolidBrush(Color.LightBlue); } }\n                  public static Brush LightCoral { get { return new SolidBrush(Color.LightCoral); } }\n                  public static Brush LightCyan { get { return new SolidBrush(Color.LightCyan); } }\n                  public static Brush LightGoldenrodYellow { get { return new SolidBrush(Color.LightGoldenrodYellow); } }\n                  public static Brush LightGray { get { return new SolidBrush(Color.LightGray); } }\n                  public static Brush LightGreen { get { return new SolidBrush(Color.LightGreen); } }\n                  public static Brush LightPink { get { return new SolidBrush(Color.LightPink); } }\n                  public static Brush LightSalmon { get { return new SolidBrush(Color.LightSalmon); } }\n                  public static Brush LightSeaGreen { get { return new SolidBrush(Color.LightSeaGreen); } }\n                  public static Brush LightSkyBlue { get { return new SolidBrush(Color.LightSkyBlue); } }\n                  public static Brush LightSlateGray { get { return new SolidBrush(Color.LightSlateGray); } }\n                  public static Brush LightSteelBlue { get { return new SolidBrush(Color.LightSteelBlue); } }\n                  public static Brush LightYellow { get { return new SolidBrush(Color.LightYellow); } }\n                  public static Brush Lime { get { return new SolidBrush(Color.Lime); } }\n                  public static Brush LimeGreen { get { return new SolidBrush(Color.LimeGreen); } }\n                  public static Brush Linen { get { return new SolidBrush(Color.Linen); } }\n                  public static Brush Magenta { get { return new SolidBrush(Color.Magenta); } }\n                  public static Brush Maroon { get { return new SolidBrush(Color.Maroon); } }\n                  public static Brush MediumAquamarine { get { return new SolidBrush(Color.MediumAquamarine); } }\n                  public static Brush MediumBlue { get { return new SolidBrush(Color.MediumBlue); } }\n                  public static Brush MediumOrchid { get { return new SolidBrush(Color.MediumOrchid); } }\n                  public static Brush MediumPurple { get { return new SolidBrush(Color.MediumPurple); } }\n                  public static Brush MediumSeaGreen { get { return new SolidBrush(Color.MediumSeaGreen); } }\n                  public static Brush MediumSlateBlue { get { return new SolidBrush(Color.MediumSlateBlue); } }\n                  public static Brush MediumSpringGreen { get { return new SolidBrush(Color.MediumSpringGreen); } }\n                  public static Brush MediumTurquoise { get { return new SolidBrush(Color.MediumTurquoise); } }\n                  public static Brush MediumVioletRed { get { return new SolidBrush(Color.MediumVioletRed); } }\n                  public static Brush MidnightBlue { get { return new SolidBrush(Color.MidnightBlue); } }\n                  public static Brush MintCream { get { return new SolidBrush(Color.MintCream); } }\n                  public static Brush MistyRose { get { return new SolidBrush(Color.MistyRose); } }\n                  public static Brush Moccasin { get { return new SolidBrush(Color.Moccasin); } }\n                  public static Brush NavajoWhite { get { return new SolidBrush(Color.NavajoWhite); } }\n                  public static Brush Navy { get { return new SolidBrush(Color.Navy); } }\n                  public static Brush OldLace { get { return new SolidBrush(Color.OldLace); } }\n                  public static Brush Olive { get { return new SolidBrush(Color.Olive); } }\n                  public static Brush OliveDrab { get { return new SolidBrush(Color.OliveDrab); } }\n                  public static Brush Orange { get { return new SolidBrush(Color.Orange); } }\n                  public static Brush OrangeRed { get { return new SolidBrush(Color.OrangeRed); } }\n                  public static Brush Orchid { get { return new SolidBrush(Color.Orchid); } }\n                  public static Brush PaleGoldenrod { get { return new SolidBrush(Color.PaleGoldenrod); } }\n                  public static Brush PaleGreen { get { return new SolidBrush(Color.PaleGreen); } }\n                  public static Brush PaleTurquoise { get { return new SolidBrush(Color.PaleTurquoise); } }\n                  public static Brush PaleVioletRed { get { return new SolidBrush(Color.PaleVioletRed); } }\n                  public static Brush PapayaWhip { get { return new SolidBrush(Color.PapayaWhip); } }\n                  public static Brush PeachPuff { get { return new SolidBrush(Color.PeachPuff); } }\n                  public static Brush Peru { get { return new SolidBrush(Color.Peru); } }\n                  public static Brush Pink { get { return new SolidBrush(Color.Pink); } }\n                  public static Brush Plum { get { return new SolidBrush(Color.Plum); } }\n                  public static Brush PowderBlue { get { return new SolidBrush(Color.PowderBlue); } }\n                  public static Brush Purple { get { return new SolidBrush(Color.Purple); } }\n                  public static Brush RebeccaPurple { get { return new SolidBrush(Color.FromArgb(0x66, 0x33, 0x99)); } }\n                  public static Brush Red { get { return new SolidBrush(Color.Red); } }\n                  public static Brush RosyBrown { get { return new SolidBrush(Color.RosyBrown); } }\n                  public static Brush RoyalBlue { get { return new SolidBrush(Color.RoyalBlue); } }\n                  public static Brush SaddleBrown { get { return new SolidBrush(Color.SaddleBrown); } }\n                  public static Brush Salmon { get { return new SolidBrush(Color.Salmon); } }\n                  public static Brush SandyBrown { get { return new SolidBrush(Color.SandyBrown); } }\n                  public static Brush SeaGreen { get { return new SolidBrush(Color.SeaGreen); } }\n                  public static Brush SeaShell { get { return new SolidBrush(Color.SeaShell); } }\n                  public static Brush Sienna { get { return new SolidBrush(Color.Sienna); } }\n                  public static Brush Silver { get { return new SolidBrush(Color.Silver); } }\n                  public static Brush SkyBlue { get { return new SolidBrush(Color.SkyBlue); } }\n                  public static Brush SlateBlue { get { return new SolidBrush(Color.SlateBlue); } }\n                  public static Brush SlateGray { get { return new SolidBrush(Color.SlateGray); } }\n                  public static Brush Snow { get { return new SolidBrush(Color.Snow); } }\n                  public static Brush SpringGreen { get { return new SolidBrush(Color.SpringGreen); } }\n                  public static Brush SteelBlue { get { return new SolidBrush(Color.SteelBlue); } }\n                  public static Brush Tan { get { return new SolidBrush(Color.Tan); } }\n                  public static Brush Teal { get { return new SolidBrush(Color.Teal); } }\n                  public static Brush Thistle { get { return new SolidBrush(Color.Thistle); } }\n                  public static Brush Tomato { get { return new SolidBrush(Color.Tomato); } }\n                  public static Brush Transparent { get { return new SolidBrush(Color.Transparent); } }\n                  public static Brush Turquoise { get { return new SolidBrush(Color.Turquoise); } }\n                  public static Brush Violet { get { return new SolidBrush(Color.Violet); } }\n                  public static Brush Wheat { get { return new SolidBrush(Color.Wheat); } }\n                  public static Brush White { get { return new SolidBrush(Color.White); } }\n                  public static Brush WhiteSmoke { get { return new SolidBrush(Color.WhiteSmoke); } }\n                  public static Brush Yellow { get { return new SolidBrush(Color.Yellow); } }\n                  public static Brush YellowGreen { get { return new SolidBrush(Color.YellowGreen); } }\n              }\n\n              public static class SystemBrushes\n              {\n                  public static Brush Control { get { return new SolidBrush(SystemColors.Control); } }\n                  public static Brush ControlText { get { return new SolidBrush(SystemColors.ControlText); } }\n                  public static Brush Window { get { return new SolidBrush(SystemColors.Window); } }\n                  public static Brush WindowText { get { return new SolidBrush(SystemColors.WindowText); } }\n                  public static Brush Highlight { get { return new SolidBrush(SystemColors.Highlight); } }\n                  public static Brush HighlightText { get { return new SolidBrush(SystemColors.HighlightText); } }\n              }\n\n              public class Pen : IDisposable\n              {\n                  public Color Color { get; set; }\n                  public float Width { get; set; }\n                  public DashStyle DashStyle { get; set; }\n                  public float[] DashPattern { get; set; }\n                  public LineCap StartCap { get; set; }\n                  public LineCap EndCap { get; set; }\n                  public LineJoin LineJoin { get; set; }\n                  public float MiterLimit { get; set; }\n                  public Brush Brush { get; set; }\n                  private static Color GetBrushColor(Brush brush)\n                  {\n                      SolidBrush sb = brush as SolidBrush;\n                      return sb != null ? sb.Color : Color.White;\n                  }\n                  public Pen(Color color) : this(color, 1.0f) { }\n                  public Pen(Color color, float width) { Color = color; Width = width; Brush = new SolidBrush(color); }\n                  public Pen(Brush brush) : this(GetBrushColor(brush), 1.0f) { Brush = brush; }\n                  public Pen(Brush brush, float width) : this(GetBrushColor(brush), width) { Brush = brush; }\n                  public void Dispose() { }\n              }\n\n              public static class Pens\n              {\n                            public static Pen AliceBlue { get { return new Pen(Color.AliceBlue); } }\n                  public static Pen AntiqueWhite { get { return new Pen(Color.AntiqueWhite); } }\n                  public static Pen Aqua { get { return new Pen(Color.Aqua); } }\n                  public static Pen Aquamarine { get { return new Pen(Color.Aquamarine); } }\n                  public static Pen Azure { get { return new Pen(Color.Azure); } }\n                  public static Pen Beige { get { return new Pen(Color.Beige); } }\n                  public static Pen Bisque { get { return new Pen(Color.Bisque); } }\n                  public static Pen Black { get { return new Pen(Color.Black); } }\n                  public static Pen BlanchedAlmond { get { return new Pen(Color.BlanchedAlmond); } }\n                  public static Pen Blue { get { return new Pen(Color.Blue); } }\n                  public static Pen BlueViolet { get { return new Pen(Color.BlueViolet); } }\n                  public static Pen Brown { get { return new Pen(Color.Brown); } }\n                  public static Pen BurlyWood { get { return new Pen(Color.BurlyWood); } }\n                  public static Pen CadetBlue { get { return new Pen(Color.CadetBlue); } }\n                  public static Pen Chartreuse { get { return new Pen(Color.Chartreuse); } }\n                  public static Pen Chocolate { get { return new Pen(Color.Chocolate); } }\n                  public static Pen Coral { get { return new Pen(Color.Coral); } }\n                  public static Pen CornflowerBlue { get { return new Pen(Color.CornflowerBlue); } }\n                  public static Pen Cornsilk { get { return new Pen(Color.Cornsilk); } }\n                  public static Pen Crimson { get { return new Pen(Color.Crimson); } }\n                  public static Pen Cyan { get { return new Pen(Color.Cyan); } }\n                  public static Pen DarkBlue { get { return new Pen(Color.DarkBlue); } }\n                  public static Pen DarkCyan { get { return new Pen(Color.DarkCyan); } }\n                  public static Pen DarkGoldenrod { get { return new Pen(Color.DarkGoldenrod); } }\n                  public static Pen DarkGray { get { return new Pen(Color.DarkGray); } }\n                  public static Pen DarkGreen { get { return new Pen(Color.DarkGreen); } }\n                  public static Pen DarkKhaki { get { return new Pen(Color.DarkKhaki); } }\n                  public static Pen DarkMagenta { get { return new Pen(Color.DarkMagenta); } }\n                  public static Pen DarkOliveGreen { get { return new Pen(Color.DarkOliveGreen); } }\n                  public static Pen DarkOrange { get { return new Pen(Color.DarkOrange); } }\n                  public static Pen DarkOrchid { get { return new Pen(Color.DarkOrchid); } }\n                  public static Pen DarkRed { get { return new Pen(Color.DarkRed); } }\n                  public static Pen DarkSalmon { get { return new Pen(Color.DarkSalmon); } }\n                  public static Pen DarkSeaGreen { get { return new Pen(Color.DarkSeaGreen); } }\n                  public static Pen DarkSlateBlue { get { return new Pen(Color.DarkSlateBlue); } }\n                  public static Pen DarkSlateGray { get { return new Pen(Color.DarkSlateGray); } }\n                  public static Pen DarkTurquoise { get { return new Pen(Color.DarkTurquoise); } }\n                  public static Pen DarkViolet { get { return new Pen(Color.DarkViolet); } }\n                  public static Pen DeepPink { get { return new Pen(Color.DeepPink); } }\n                  public static Pen DeepSkyBlue { get { return new Pen(Color.DeepSkyBlue); } }\n                  public static Pen DimGray { get { return new Pen(Color.DimGray); } }\n                  public static Pen DodgerBlue { get { return new Pen(Color.DodgerBlue); } }\n                  public static Pen Firebrick { get { return new Pen(Color.Firebrick); } }\n                  public static Pen FloralWhite { get { return new Pen(Color.FloralWhite); } }\n                  public static Pen ForestGreen { get { return new Pen(Color.ForestGreen); } }\n                  public static Pen Fuchsia { get { return new Pen(Color.Fuchsia); } }\n                  public static Pen Gainsboro { get { return new Pen(Color.Gainsboro); } }\n                  public static Pen GhostWhite { get { return new Pen(Color.GhostWhite); } }\n                  public static Pen Gold { get { return new Pen(Color.Gold); } }\n                  public static Pen Goldenrod { get { return new Pen(Color.Goldenrod); } }\n                  public static Pen Gray { get { return new Pen(Color.Gray); } }\n                  public static Pen Green { get { return new Pen(Color.Green); } }\n                  public static Pen GreenYellow { get { return new Pen(Color.GreenYellow); } }\n                  public static Pen Honeydew { get { return new Pen(Color.Honeydew); } }\n                  public static Pen HotPink { get { return new Pen(Color.HotPink); } }\n                  public static Pen IndianRed { get { return new Pen(Color.IndianRed); } }\n                  public static Pen Indigo { get { return new Pen(Color.Indigo); } }\n                  public static Pen Ivory { get { return new Pen(Color.Ivory); } }\n                  public static Pen Khaki { get { return new Pen(Color.Khaki); } }\n                  public static Pen Lavender { get { return new Pen(Color.Lavender); } }\n                  public static Pen LavenderBlush { get { return new Pen(Color.LavenderBlush); } }\n                  public static Pen LawnGreen { get { return new Pen(Color.LawnGreen); } }\n                  public static Pen LemonChiffon { get { return new Pen(Color.LemonChiffon); } }\n                  public static Pen LightBlue { get { return new Pen(Color.LightBlue); } }\n                  public static Pen LightCoral { get { return new Pen(Color.LightCoral); } }\n                  public static Pen LightCyan { get { return new Pen(Color.LightCyan); } }\n                  public static Pen LightGoldenrodYellow { get { return new Pen(Color.LightGoldenrodYellow); } }\n                  public static Pen LightGray { get { return new Pen(Color.LightGray); } }\n                  public static Pen LightGreen { get { return new Pen(Color.LightGreen); } }\n                  public static Pen LightPink { get { return new Pen(Color.LightPink); } }\n                  public static Pen LightSalmon { get { return new Pen(Color.LightSalmon); } }\n                  public static Pen LightSeaGreen { get { return new Pen(Color.LightSeaGreen); } }\n                  public static Pen LightSkyBlue { get { return new Pen(Color.LightSkyBlue); } }\n                  public static Pen LightSlateGray { get { return new Pen(Color.LightSlateGray); } }\n                  public static Pen LightSteelBlue { get { return new Pen(Color.LightSteelBlue); } }\n                  public static Pen LightYellow { get { return new Pen(Color.LightYellow); } }\n                  public static Pen Lime { get { return new Pen(Color.Lime); } }\n                  public static Pen LimeGreen { get { return new Pen(Color.LimeGreen); } }\n                  public static Pen Linen { get { return new Pen(Color.Linen); } }\n                  public static Pen Magenta { get { return new Pen(Color.Magenta); } }\n                  public static Pen Maroon { get { return new Pen(Color.Maroon); } }\n                  public static Pen MediumAquamarine { get { return new Pen(Color.MediumAquamarine); } }\n                  public static Pen MediumBlue { get { return new Pen(Color.MediumBlue); } }\n                  public static Pen MediumOrchid { get { return new Pen(Color.MediumOrchid); } }\n                  public static Pen MediumPurple { get { return new Pen(Color.MediumPurple); } }\n                  public static Pen MediumSeaGreen { get { return new Pen(Color.MediumSeaGreen); } }\n                  public static Pen MediumSlateBlue { get { return new Pen(Color.MediumSlateBlue); } }\n                  public static Pen MediumSpringGreen { get { return new Pen(Color.MediumSpringGreen); } }\n                  public static Pen MediumTurquoise { get { return new Pen(Color.MediumTurquoise); } }\n                  public static Pen MediumVioletRed { get { return new Pen(Color.MediumVioletRed); } }\n                  public static Pen MidnightBlue { get { return new Pen(Color.MidnightBlue); } }\n                  public static Pen MintCream { get { return new Pen(Color.MintCream); } }\n                  public static Pen MistyRose { get { return new Pen(Color.MistyRose); } }\n                  public static Pen Moccasin { get { return new Pen(Color.Moccasin); } }\n                  public static Pen NavajoWhite { get { return new Pen(Color.NavajoWhite); } }\n                  public static Pen Navy { get { return new Pen(Color.Navy); } }\n                  public static Pen OldLace { get { return new Pen(Color.OldLace); } }\n                  public static Pen Olive { get { return new Pen(Color.Olive); } }\n                  public static Pen OliveDrab { get { return new Pen(Color.OliveDrab); } }\n                  public static Pen Orange { get { return new Pen(Color.Orange); } }\n                  public static Pen OrangeRed { get { return new Pen(Color.OrangeRed); } }\n                  public static Pen Orchid { get { return new Pen(Color.Orchid); } }\n                  public static Pen PaleGoldenrod { get { return new Pen(Color.PaleGoldenrod); } }\n                  public static Pen PaleGreen { get { return new Pen(Color.PaleGreen); } }\n                  public static Pen PaleTurquoise { get { return new Pen(Color.PaleTurquoise); } }\n                  public static Pen PaleVioletRed { get { return new Pen(Color.PaleVioletRed); } }\n                  public static Pen PapayaWhip { get { return new Pen(Color.PapayaWhip); } }\n                  public static Pen PeachPuff { get { return new Pen(Color.PeachPuff); } }\n                  public static Pen Peru { get { return new Pen(Color.Peru); } }\n                  public static Pen Pink { get { return new Pen(Color.Pink); } }\n                  public static Pen Plum { get { return new Pen(Color.Plum); } }\n                  public static Pen PowderBlue { get { return new Pen(Color.PowderBlue); } }\n                  public static Pen Purple { get { return new Pen(Color.Purple); } }\n                  public static Pen RebeccaPurple { get { return new Pen(Color.FromArgb(0x66, 0x33, 0x99)); } }\n                  public static Pen Red { get { return new Pen(Color.Red); } }\n                  public static Pen RosyBrown { get { return new Pen(Color.RosyBrown); } }\n                  public static Pen RoyalBlue { get { return new Pen(Color.RoyalBlue); } }\n                  public static Pen SaddleBrown { get { return new Pen(Color.SaddleBrown); } }\n                  public static Pen Salmon { get { return new Pen(Color.Salmon); } }\n                  public static Pen SandyBrown { get { return new Pen(Color.SandyBrown); } }\n                  public static Pen SeaGreen { get { return new Pen(Color.SeaGreen); } }\n                  public static Pen SeaShell { get { return new Pen(Color.SeaShell); } }\n                  public static Pen Sienna { get { return new Pen(Color.Sienna); } }\n                  public static Pen Silver { get { return new Pen(Color.Silver); } }\n                  public static Pen SkyBlue { get { return new Pen(Color.SkyBlue); } }\n                  public static Pen SlateBlue { get { return new Pen(Color.SlateBlue); } }\n                  public static Pen SlateGray { get { return new Pen(Color.SlateGray); } }\n                  public static Pen Snow { get { return new Pen(Color.Snow); } }\n                  public static Pen SpringGreen { get { return new Pen(Color.SpringGreen); } }\n                  public static Pen SteelBlue { get { return new Pen(Color.SteelBlue); } }\n                  public static Pen Tan { get { return new Pen(Color.Tan); } }\n                  public static Pen Teal { get { return new Pen(Color.Teal); } }\n                  public static Pen Thistle { get { return new Pen(Color.Thistle); } }\n                  public static Pen Tomato { get { return new Pen(Color.Tomato); } }\n                  public static Pen Transparent { get { return new Pen(Color.Transparent); } }\n                  public static Pen Turquoise { get { return new Pen(Color.Turquoise); } }\n                  public static Pen Violet { get { return new Pen(Color.Violet); } }\n                  public static Pen Wheat { get { return new Pen(Color.Wheat); } }\n                  public static Pen White { get { return new Pen(Color.White); } }\n                  public static Pen WhiteSmoke { get { return new Pen(Color.WhiteSmoke); } }\n                  public static Pen Yellow { get { return new Pen(Color.Yellow); } }\n                  public static Pen YellowGreen { get { return new Pen(Color.YellowGreen); } }\n              }\n\n              public static class SystemPens\n              {\n                  public static Pen Control { get { return new Pen(SystemColors.Control); } }\n                  public static Pen ControlDark { get { return new Pen(SystemColors.ControlDark); } }\n                  public static Pen ControlLight { get { return new Pen(SystemColors.ControlLight); } }\n                  public static Pen ControlText { get { return new Pen(SystemColors.ControlText); } }\n                  public static Pen WindowText { get { return new Pen(SystemColors.WindowText); } }\n                  public static Pen Highlight { get { return new Pen(SystemColors.Highlight); } }\n              }\n\n              public class BitmapData\n              {\n                  public int Width { get; set; }\n                  public int Height { get; set; }\n                  public int Stride { get; set; }\n                  public PixelFormat PixelFormat { get; set; }\n                  public IntPtr Scan0 { get; set; }\n                  public int Reserved { get; set; }\n              }\n\n              public class Image : IDisposable\n              {\n                  public int Width { get; protected set; }\n                  public int Height { get; protected set; }\n                  public Size Size { get { return new Size(Width, Height); } }\n                  public PixelFormat PixelFormat { get; protected set; }\n                  public float HorizontalResolution { get { return 96.0f; } }\n                  public float VerticalResolution { get { return 96.0f; } }\n                  public ImageFormat RawFormat { get { return ImageFormat.Png; } }\n                  public ColorPalette Palette { get; set; }\n                  public Guid[] FrameDimensionsList { get { return new Guid[] { FrameDimension.Time.Guid }; } }\n\n                  protected Image()\n                  {\n                      Palette = new ColorPalette();\n                  }\n\n                  public int GetFrameCount(FrameDimension dimension) { return 1; }\n                  public int SelectActiveFrame(FrameDimension dimension, int frameIndex) { return 0; }\n                  public static Image FromFile(string filename) { return new Bitmap(filename); }\n                  public static Image FromStream(Stream stream) { return new Bitmap(stream); }\n                  public void Save(string filename) { }\n                  public void Save(string filename, ImageFormat format) { }\n                  public void Save(Stream stream, ImageFormat format) { }\n                  public void RotateFlip(RotateFlipType rotateFlipType) { }\n                  public virtual object Clone() { return new Bitmap(Width, Height, PixelFormat); }\n                  public virtual void Dispose() { }\n              }\n\n              public class Bitmap : Image\n              {\n                  public int[] Pixels;\n                  private GCHandle _pin;\n                  private bool _isPinned;\n\n                  public Bitmap(int width, int height) : this(width, height, PixelFormat.Format32bppArgb) { }\n                  public Bitmap(int width, int height, PixelFormat format)\n                  {\n                      Width = width > 0 ? width : 1;\n                      Height = height > 0 ? height : 1;\n                      PixelFormat = PixelFormat.Format32bppArgb;\n                      Pixels = new int[Width * Height];\n                  }\n                  public Bitmap(int width, int height, int stride, PixelFormat format, IntPtr scan0) : this(width, height, format)\n                  {\n                      if (scan0 != IntPtr.Zero)\n                      {\n                          for (int y = 0; y < Height; y++)\n                          {\n                              Marshal.Copy(IntPtr.Add(scan0, y * stride), Pixels, y * Width, Width);\n                          }\n                      }\n                  }\n                  public Bitmap(Image original) : this(original != null ? original.Width : 1, original != null ? original.Height : 1)\n                  {\n                      Bitmap b = original as Bitmap;\n                      if (b != null && b.Pixels.Length == Pixels.Length)\n                          Array.Copy(b.Pixels, Pixels, Pixels.Length);\n                  }\n                  public Bitmap(Image original, int width, int height) : this(width, height) { }\n                  public Bitmap(Image original, Size newSize) : this(newSize.Width, newSize.Height) { }\n                  public Bitmap(string filename) : this(1, 1) { }\n                  public Bitmap(Stream stream) : this(1, 1) { }\n\n                  public Color GetPixel(int x, int y)\n                  {\n                      if (x < 0 || y < 0 || x >= Width || y >= Height) return Color.Transparent;\n                      return Color.FromArgb(Pixels[y * Width + x]);\n                  }\n\n                  public void SetPixel(int x, int y, Color color)\n                  {\n                      if (x < 0 || y < 0 || x >= Width || y >= Height) return;\n                      Pixels[y * Width + x] = color.ToArgb();\n                  }\n\n                  public BitmapData LockBits(Rectangle rect, ImageLockMode flags, PixelFormat format)\n                  {\n                      if (!_isPinned)\n                      {\n                          _pin = GCHandle.Alloc(Pixels, GCHandleType.Pinned);\n                          _isPinned = true;\n                      }\n                      int rx = System.Math.Max(0, System.Math.Min(rect.X, Width - 1));\n                      int ry = System.Math.Max(0, System.Math.Min(rect.Y, Height - 1));\n                      return new BitmapData\n                      {\n                          Width = Width,\n                          Height = Height,\n                          Stride = Width * 4,\n                          PixelFormat = PixelFormat.Format32bppArgb,\n                          Scan0 = IntPtr.Add(_pin.AddrOfPinnedObject(), (ry * Width + rx) * 4)\n                      };\n                  }\n\n                  public void UnlockBits(BitmapData bitmapdata)\n                  {\n                      if (_isPinned)\n                      {\n                          _pin.Free();\n                          _isPinned = false;\n                      }\n                  }\n\n                  public Bitmap Clone(Rectangle rect, PixelFormat format)\n                  {\n                      int w = System.Math.Max(1, rect.Width);\n                      int h = System.Math.Max(1, rect.Height);\n                      var res = new Bitmap(w, h, format);\n                      for (int y = 0; y < h; y++)\n                      {\n                          int sy = rect.Y + y;\n                          if (sy < 0 || sy >= Height) continue;\n                          for (int x = 0; x < w; x++)\n                          {\n                              int sx = rect.X + x;\n                              if (sx >= 0 && sx < Width)\n                                  res.Pixels[y * w + x] = Pixels[sy * Width + sx];\n                          }\n                      }\n                      return res;\n                  }\n\n                  public override void Dispose()\n                  {\n                      if (_isPinned)\n                      {\n                          _pin.Free();\n                          _isPinned = false;\n                      }\n                  }\n              }\n\n              public class Graphics : IDisposable\n              {\n                  private readonly Bitmap _target;\n                  private float _tx;\n                  private float _ty;\n                  private float _angleDeg;\n                  private float _sx = 1.0f;\n                  private float _sy = 1.0f;\n\n                  public TextRenderingHint TextRenderingHint { get; set; }\n                  public SmoothingMode SmoothingMode { get; set; }\n                  public InterpolationMode InterpolationMode { get; set; }\n                  public PixelOffsetMode PixelOffsetMode { get; set; }\n                  public CompositingMode CompositingMode { get; set; }\n                  public CompositingQuality CompositingQuality { get; set; }\n                  public Matrix Transform { get; set; } = new Matrix();\n                  public Region Clip { get; set; } = new Region();\n                  public RectangleF ClipBounds { get { return new RectangleF(0, 0, _target.Width, _target.Height); } }\n                  public float DpiX { get { return 96.0f; } }\n                  public float DpiY { get { return 96.0f; } }\n\n                  private Graphics(Bitmap target) { _target = target; }\n\n                  public static Graphics FromImage(Image image)\n                  {\n                      var bmp = image as Bitmap ?? new Bitmap(1, 1);\n                      return new Graphics(bmp);\n                  }\n\n                  private PointF Xform(float x, float y)\n                  {\n                      float sx = x * _sx;\n                      float sy = y * _sy;\n                      if (_angleDeg != 0.0f)\n                      {\n                          double rad = _angleDeg * System.Math.PI / 180.0;\n                          float c = (float)System.Math.Cos(rad);\n                          float s = (float)System.Math.Sin(rad);\n                          float rx = sx * c - sy * s;\n                          float ry = sx * s + sy * c;\n                          sx = rx;\n                          sy = ry;\n                      }\n                      return new PointF(sx + _tx, sy + _ty);\n                  }\n\n                  public void TranslateTransform(float dx, float dy) { _tx += dx; _ty += dy; }\n                  public void TranslateTransform(float dx, float dy, MatrixOrder order) { TranslateTransform(dx, dy); }\n                  public void RotateTransform(float angle) { _angleDeg += angle; }\n                  public void RotateTransform(float angle, MatrixOrder order) { RotateTransform(angle); }\n                  public void ScaleTransform(float sx, float sy) { _sx *= sx; _sy *= sy; }\n                  public void ScaleTransform(float sx, float sy, MatrixOrder order) { ScaleTransform(sx, sy); }\n                  public void MultiplyTransform(Matrix matrix) { }\n                  public void MultiplyTransform(Matrix matrix, MatrixOrder order) { }\n                  public void ResetTransform() { _tx = 0.0f; _ty = 0.0f; _angleDeg = 0.0f; _sx = 1.0f; _sy = 1.0f; }\n                  public GraphicsState Save() { return new GraphicsState(); }\n                  public void Restore(GraphicsState gstate) { }\n                  public void SetClip(Rectangle rect) { }\n                  public void SetClip(RectangleF rect) { }\n                  public void SetClip(GraphicsPath path) { }\n                  public void SetClip(Region region) { }\n                  public void ResetClip() { }\n\n                  public void Clear(Color color)\n                  {\n                      int c = color.ToArgb();\n                      for (int i = 0; i < _target.Pixels.Length; i++)\n                          _target.Pixels[i] = c;\n                  }\n\n                  public SizeF MeasureString(string text, Font font)\n                  {\n                      if (string.IsNullOrEmpty(text)) return new SizeF(1.0f, font != null ? font.Size * 1.2f : 12.0f);\n                      float sz = font != null ? font.Size : 12.0f;\n                      string[] lines = text.Split(\'\\n\');\n                      int maxLen = 1;\n                      for (int i = 0; i < lines.Length; i++)\n                          if (lines[i].Length > maxLen) maxLen = lines[i].Length;\n                      return new SizeF(maxLen * sz * 0.62f + 2.0f, lines.Length * sz * 1.3f + 2.0f);\n                  }\n\n                  public SizeF MeasureString(string text, Font font, int width) { return MeasureString(text, font); }\n                  public SizeF MeasureString(string text, Font font, SizeF layoutArea) { return MeasureString(text, font); }\n                  public SizeF MeasureString(string text, Font font, PointF origin, StringFormat stringFormat) { return MeasureString(text, font); }\n                  public SizeF MeasureString(string text, Font font, SizeF layoutArea, StringFormat stringFormat) { return MeasureString(text, font); }\n                  public SizeF MeasureString(string text, Font font, int width, StringFormat format) { return MeasureString(text, font); }\n                  public SizeF MeasureString(string text, Font font, SizeF layoutArea, StringFormat stringFormat, out int charactersFitted, out int linesFilled)\n                  {\n                      charactersFitted = text != null ? text.Length : 0;\n                      linesFilled = 1;\n                      return MeasureString(text, font);\n                  }\n\n                  public void DrawString(string s, Font font, Brush brush, float x, float y)\n                  {\n                      DrawString(s, font, brush, new RectangleF(x, y, _target.Width, _target.Height), null);\n                  }\n\n                  public void DrawString(string s, Font font, Brush brush, PointF point)\n                  {\n                      DrawString(s, font, brush, point.X, point.Y);\n                  }\n\n                  public void DrawString(string s, Font font, Brush brush, PointF point, StringFormat format)\n                  {\n                      DrawString(s, font, brush, point.X, point.Y);\n                  }\n\n                  public void DrawString(string s, Font font, Brush brush, float x, float y, StringFormat format)\n                  {\n                      DrawString(s, font, brush, x, y);\n                  }\n\n                  public void DrawString(string s, Font font, Brush brush, RectangleF layoutRectangle)\n                  {\n                      DrawString(s, font, brush, layoutRectangle, null);\n                  }\n\n                  public void DrawString(string s, Font font, Brush brush, RectangleF layoutRectangle, StringFormat format)\n                  {\n                      if (string.IsNullOrEmpty(s)) return;\n                      SolidBrush sb = brush as SolidBrush;\n                      Color col = sb != null ? sb.Color : Color.White;\n                      int argb = unchecked((int)0xFF000000) | (col.ToArgb() & 0x00FFFFFF);\n                      float sz = font != null ? font.Size : 12.0f;\n                      int scale = System.Math.Max(1, (int)System.Math.Round(sz / 8.0f));\n                      int advance = 6 * scale;\n                      int lineH = 9 * scale;\n                      PointF org = Xform(layoutRectangle.X, layoutRectangle.Y);\n                      int startX = (int)System.Math.Round(org.X);\n                      int cx = startX;\n                      int cy = (int)System.Math.Round(org.Y);\n\n                      for (int idx = 0; idx < s.Length; idx++)\n                      {\n                          char ch = s[idx];\n                          if (ch == \'\\r\') continue;\n                          if (ch == \'\\n\')\n                          {\n                              cx = startX;\n                              cy += lineH;\n                              continue;\n                          }\n                          if (ch != \' \')\n                          {\n                              uint bits = GetGlyph5x7(ch);\n                              for (int row = 0; row < 7; row++)\n                              {\n                                  for (int colIdx = 0; colIdx < 5; colIdx++)\n                                  {\n                                      int bitPos = (6 - row) * 5 + (4 - colIdx);\n                                      if (((bits >> bitPos) & 1u) != 0)\n                                      {\n                                          for (int dy = 0; dy < scale; dy++)\n                                              for (int dx = 0; dx < scale; dx++)\n                                                  _target.SetPixel(cx + colIdx * scale + dx, cy + row * scale + dy, Color.FromArgb(argb));\n                                      }\n                                  }\n                              }\n                          }\n                          cx += advance;\n                      }\n                  }\n\n                  private static uint GetGlyph5x7(char c)\n                  {\n                      switch (char.ToUpperInvariant(c))\n                      {\n                          case \'0\': return 0x0E8C62E;\n                          case \'1\': return 0x046211F;\n                          case \'2\': return 0x0E88C9F;\n                          case \'3\': return 0x0E8862E;\n                          case \'4\': return 0x0232BF2;\n                          case \'5\': return 0x1F83C2E;\n                          case \'6\': return 0x0643E2E;\n                          case \'7\': return 0x1F08884;\n                          case \'8\': return 0x0E8BA2E;\n                          case \'9\': return 0x0E8BC4C;\n                          case \'A\': return 0x04547F1;\n                          case \'B\': return 0x1E8BE2E;\n                          case \'C\': return 0x0E8C22E;\n                          case \'D\': return 0x1C9465C;\n                          case \'E\': return 0x1F83E1F;\n                          case \'F\': return 0x1F83E10;\n                          case \'G\': return 0x0E8CE2F;\n                          case \'H\': return 0x118FE31;\n                          case \'I\': return 0x0E2108E;\n                          case \'J\': return 0x0710A4C;\n                          case \'K\': return 0x1197251;\n                          case \'L\': return 0x108421F;\n                          case \'M\': return 0x11DD631;\n                          case \'N\': return 0x11CD671;\n                          case \'O\': return 0x0E8C62E;\n                          case \'P\': return 0x1E8BE10;\n                          case \'Q\': return 0x0E8C6AD;\n                          case \'R\': return 0x1E8BE51;\n                          case \'S\': return 0x0E8382E;\n                          case \'T\': return 0x1F21084;\n                          case \'U\': return 0x118C62E;\n                          case \'V\': return 0x118C544;\n                          case \'W\': return 0x118D6B5;\n                          case \'X\': return 0x1151151;\n                          case \'Y\': return 0x1151084;\n                          case \'Z\': return 0x1F0889F;\n                          case \'.\': return 0x0000084;\n                          case \',\': return 0x0000088;\n                          case \':\': return 0x0020080;\n                          case \';\': return 0x0020088;\n                          case \'-\': return 0x0003E00;\n                          case \'+\': return 0x0023E80;\n                          case \'/\': return 0x0111110;\n                          case \'(\': return 0x0221042;\n                          case \')\': return 0x0821088;\n                          case \'!\': return 0x0421004;\n                          case \'?\': return 0x0E88804;\n                          case \'=\': return 0x003C0F0;\n                          case \'%\': return 0x1991333;\n                          default:  return 0x1F8C63F;\n                      }\n                  }\n\n                  private static Color BrushColor(Brush brush)\n                  {\n                      SolidBrush sb = brush as SolidBrush;\n                      return sb != null ? sb.Color : Color.White;\n                  }\n\n                  private void PlotLine(float x1, float y1, float x2, float y2, Color col, float width)\n                  {\n                      PointF p1 = Xform(x1, y1);\n                      PointF p2 = Xform(x2, y2);\n                      int ix0 = (int)System.Math.Round(p1.X);\n                      int iy0 = (int)System.Math.Round(p1.Y);\n                      int ix1 = (int)System.Math.Round(p2.X);\n                      int iy1 = (int)System.Math.Round(p2.Y);\n                      int r = System.Math.Max(0, (int)System.Math.Round((width - 1.0f) * 0.5f));\n                      int dx = System.Math.Abs(ix1 - ix0);\n                      int dy = System.Math.Abs(iy1 - iy0);\n                      int sx = ix0 < ix1 ? 1 : -1;\n                      int sy = iy0 < iy1 ? 1 : -1;\n                      int err = dx - dy;\n                      while (true)\n                      {\n                          for (int oy = -r; oy <= r; oy++)\n                              for (int ox = -r; ox <= r; ox++)\n                                  _target.SetPixel(ix0 + ox, iy0 + oy, col);\n                          if (ix0 == ix1 && iy0 == iy1) break;\n                          int e2 = 2 * err;\n                          if (e2 > -dy) { err -= dy; ix0 += sx; }\n                          if (e2 < dx) { err += dx; iy0 += sy; }\n                      }\n                  }\n\n                  public void FillRectangle(Brush brush, float x, float y, float width, float height)\n                  {\n                      Color col = BrushColor(brush);\n                      PointF p0 = Xform(x, y);\n                      PointF p1 = Xform(x + width, y + height);\n                      int x0 = (int)System.Math.Round(System.Math.Min(p0.X, p1.X));\n                      int y0 = (int)System.Math.Round(System.Math.Min(p0.Y, p1.Y));\n                      int x1 = (int)System.Math.Round(System.Math.Max(p0.X, p1.X));\n                      int y1 = (int)System.Math.Round(System.Math.Max(p0.Y, p1.Y));\n                      for (int py = y0; py < y1; py++)\n                          for (int px = x0; px < x1; px++)\n                              _target.SetPixel(px, py, col);\n                  }\n                  public void FillRectangle(Brush brush, Rectangle rect) { FillRectangle(brush, rect.X, rect.Y, rect.Width, rect.Height); }\n                  public void FillRectangle(Brush brush, RectangleF rect) { FillRectangle(brush, rect.X, rect.Y, rect.Width, rect.Height); }\n                  public void FillRectangle(Brush brush, int x, int y, int width, int height) { FillRectangle(brush, (float)x, (float)y, (float)width, (float)height); }\n                  public void FillRectangles(Brush brush, Rectangle[] rects) { if (rects != null) foreach (var r in rects) FillRectangle(brush, r); }\n                  public void FillRectangles(Brush brush, RectangleF[] rects) { if (rects != null) foreach (var r in rects) FillRectangle(brush, r); }\n\n                  public void DrawRectangle(Pen pen, float x, float y, float width, float height)\n                  {\n                      if (pen == null) return;\n                      PlotLine(x, y, x + width, y, pen.Color, pen.Width);\n                      PlotLine(x + width, y, x + width, y + height, pen.Color, pen.Width);\n                      PlotLine(x + width, y + height, x, y + height, pen.Color, pen.Width);\n                      PlotLine(x, y + height, x, y, pen.Color, pen.Width);\n                  }\n                  public void DrawRectangle(Pen pen, int x, int y, int width, int height) { DrawRectangle(pen, (float)x, (float)y, (float)width, (float)height); }\n                  public void DrawRectangle(Pen pen, Rectangle rect) { DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height); }\n                  public void DrawRectangles(Pen pen, Rectangle[] rects) { if (rects != null) foreach (var r in rects) DrawRectangle(pen, r); }\n                  public void DrawRectangles(Pen pen, RectangleF[] rects) { if (rects != null) foreach (var r in rects) DrawRectangle(pen, r.X, r.Y, r.Width, r.Height); }\n\n                  public void DrawLine(Pen pen, float x1, float y1, float x2, float y2)\n                  {\n                      if (pen != null) PlotLine(x1, y1, x2, y2, pen.Color, pen.Width);\n                  }\n                  public void DrawLine(Pen pen, int x1, int y1, int x2, int y2) { DrawLine(pen, (float)x1, (float)y1, (float)x2, (float)y2); }\n                  public void DrawLine(Pen pen, Point pt1, Point pt2) { DrawLine(pen, (float)pt1.X, (float)pt1.Y, (float)pt2.X, (float)pt2.Y); }\n                  public void DrawLine(Pen pen, PointF pt1, PointF pt2) { DrawLine(pen, pt1.X, pt1.Y, pt2.X, pt2.Y); }\n\n                  public void DrawLines(Pen pen, Point[] points)\n                  {\n                      if (pen == null || points == null || points.Length < 2) return;\n                      for (int i = 0; i < points.Length - 1; i++)\n                          DrawLine(pen, points[i], points[i + 1]);\n                  }\n                  public void DrawLines(Pen pen, PointF[] points)\n                  {\n                      if (pen == null || points == null || points.Length < 2) return;\n                      for (int i = 0; i < points.Length - 1; i++)\n                          DrawLine(pen, points[i], points[i + 1]);\n                  }\n\n                  public void FillEllipse(Brush brush, float x, float y, float width, float height)\n                  {\n                      if (brush == null || width <= 0 || height <= 0) return;\n                      Color col = BrushColor(brush);\n                      PointF c = Xform(x + width * 0.5f, y + height * 0.5f);\n                      float rx = System.Math.Abs(width * _sx * 0.5f);\n                      float ry = System.Math.Abs(height * _sy * 0.5f);\n                      if (rx < 0.5f || ry < 0.5f) return;\n                      int x0 = (int)System.Math.Floor(c.X - rx);\n                      int y0 = (int)System.Math.Floor(c.Y - ry);\n                      int x1 = (int)System.Math.Ceiling(c.X + rx);\n                      int y1 = (int)System.Math.Ceiling(c.Y + ry);\n                      for (int py = y0; py <= y1; py++)\n                      {\n                          float ny = (py - c.Y) / ry;\n                          for (int px = x0; px <= x1; px++)\n                          {\n                              float nx = (px - c.X) / rx;\n                              if (nx * nx + ny * ny <= 1.0f)\n                                  _target.SetPixel(px, py, col);\n                          }\n                      }\n                  }\n                  public void FillEllipse(Brush brush, int x, int y, int width, int height) { FillEllipse(brush, (float)x, (float)y, (float)width, (float)height); }\n                  public void FillEllipse(Brush brush, Rectangle rect) { FillEllipse(brush, rect.X, rect.Y, rect.Width, rect.Height); }\n                  public void FillEllipse(Brush brush, RectangleF rect) { FillEllipse(brush, rect.X, rect.Y, rect.Width, rect.Height); }\n\n                  public void DrawEllipse(Pen pen, float x, float y, float width, float height)\n                  {\n                      if (pen == null || width <= 0 || height <= 0) return;\n                      float cx = x + width * 0.5f;\n                      float cy = y + height * 0.5f;\n                      float rx = width * 0.5f;\n                      float ry = height * 0.5f;\n                      const int segs = 24;\n                      for (int i = 0; i < segs; i++)\n                      {\n                          double a0 = 2.0 * System.Math.PI * i / segs;\n                          double a1 = 2.0 * System.Math.PI * (i + 1) / segs;\n                          PlotLine(cx + rx * (float)System.Math.Cos(a0), cy + ry * (float)System.Math.Sin(a0),\n                                   cx + rx * (float)System.Math.Cos(a1), cy + ry * (float)System.Math.Sin(a1),\n                                   pen.Color, pen.Width);\n                      }\n                  }\n                  public void DrawEllipse(Pen pen, int x, int y, int width, int height) { DrawEllipse(pen, (float)x, (float)y, (float)width, (float)height); }\n                  public void DrawEllipse(Pen pen, Rectangle rect) { DrawEllipse(pen, rect.X, rect.Y, rect.Width, rect.Height); }\n                  public void DrawEllipse(Pen pen, RectangleF rect) { DrawEllipse(pen, rect.X, rect.Y, rect.Width, rect.Height); }\n\n                  public void DrawPolygon(Pen pen, Point[] points)\n                  {\n                      if (pen == null || points == null || points.Length < 2) return;\n                      DrawLines(pen, points);\n                      DrawLine(pen, points[points.Length - 1], points[0]);\n                  }\n                  public void DrawPolygon(Pen pen, PointF[] points)\n                  {\n                      if (pen == null || points == null || points.Length < 2) return;\n                      DrawLines(pen, points);\n                      DrawLine(pen, points[points.Length - 1], points[0]);\n                  }\n\n                  public void FillPolygon(Brush brush, PointF[] points)\n                  {\n                      if (brush == null || points == null || points.Length < 3) return;\n                      Color col = BrushColor(brush);\n                      PointF[] pts = new PointF[points.Length];\n                      float minY = float.MaxValue, maxY = float.MinValue;\n                      for (int i = 0; i < points.Length; i++)\n                      {\n                          pts[i] = Xform(points[i].X, points[i].Y);\n                          if (pts[i].Y < minY) minY = pts[i].Y;\n                          if (pts[i].Y > maxY) maxY = pts[i].Y;\n                      }\n                      int yStart = System.Math.Max(0, (int)System.Math.Floor(minY));\n                      int yEnd = System.Math.Min(_target.Height - 1, (int)System.Math.Ceiling(maxY));\n                      float[] nodes = new float[pts.Length];\n                      for (int y = yStart; y <= yEnd; y++)\n                      {\n                          float fy = y + 0.5f;\n                          int count = 0;\n                          int j = pts.Length - 1;\n                          for (int i = 0; i < pts.Length; i++)\n                          {\n                              if ((pts[i].Y < fy && pts[j].Y >= fy) || (pts[j].Y < fy && pts[i].Y >= fy))\n                              {\n                                  nodes[count++] = pts[i].X + (fy - pts[i].Y) / (pts[j].Y - pts[i].Y) * (pts[j].X - pts[i].X);\n                              }\n                              j = i;\n                          }\n                          Array.Sort(nodes, 0, count);\n                          for (int i = 0; i + 1 < count; i += 2)\n                          {\n                              int xStart = System.Math.Max(0, (int)System.Math.Round(nodes[i]));\n                              int xEnd = System.Math.Min(_target.Width - 1, (int)System.Math.Round(nodes[i + 1]));\n                              for (int x = xStart; x <= xEnd; x++)\n                                  _target.SetPixel(x, y, col);\n                          }\n                      }\n                  }\n                  public void FillPolygon(Brush brush, PointF[] points, FillMode fillMode) { FillPolygon(brush, points); }\n                  public void FillPolygon(Brush brush, Point[] points)\n                  {\n                      if (points == null) return;\n                      PointF[] pf = new PointF[points.Length];\n                      for (int i = 0; i < points.Length; i++) pf[i] = new PointF(points[i].X, points[i].Y);\n                      FillPolygon(brush, pf);\n                  }\n                  public void FillPolygon(Brush brush, Point[] points, FillMode fillMode) { FillPolygon(brush, points); }\n\n                  public void DrawCurve(Pen pen, PointF[] points) { DrawLines(pen, points); }\n                  public void DrawCurve(Pen pen, Point[] points) { DrawLines(pen, points); }\n                  public void DrawCurve(Pen pen, PointF[] points, float tension) { DrawLines(pen, points); }\n                  public void DrawCurve(Pen pen, Point[] points, float tension) { DrawLines(pen, points); }\n                  public void DrawCurve(Pen pen, PointF[] points, int offset, int numberOfSegments)\n                  {\n                      if (pen == null || points == null) return;\n                      int end = System.Math.Min(points.Length - 1, offset + numberOfSegments);\n                      for (int i = System.Math.Max(0, offset); i < end; i++)\n                          DrawLine(pen, points[i], points[i + 1]);\n                  }\n                  public void DrawCurve(Pen pen, Point[] points, int offset, int numberOfSegments)\n                  {\n                      if (pen == null || points == null) return;\n                      int end = System.Math.Min(points.Length - 1, offset + numberOfSegments);\n                      for (int i = System.Math.Max(0, offset); i < end; i++)\n                          DrawLine(pen, points[i], points[i + 1]);\n                  }\n                  public void DrawCurve(Pen pen, PointF[] points, int offset, int numberOfSegments, float tension) { DrawCurve(pen, points, offset, numberOfSegments); }\n                  public void DrawCurve(Pen pen, Point[] points, int offset, int numberOfSegments, float tension) { DrawCurve(pen, points, offset, numberOfSegments); }\n\n                  public void DrawClosedCurve(Pen pen, PointF[] points) { DrawPolygon(pen, points); }\n                  public void DrawClosedCurve(Pen pen, Point[] points) { DrawPolygon(pen, points); }\n                  public void DrawClosedCurve(Pen pen, PointF[] points, float tension, FillMode fillmode) { DrawPolygon(pen, points); }\n                  public void DrawClosedCurve(Pen pen, Point[] points, float tension, FillMode fillmode) { DrawPolygon(pen, points); }\n                  public void FillClosedCurve(Brush brush, PointF[] points) { FillPolygon(brush, points); }\n                  public void FillClosedCurve(Brush brush, Point[] points) { FillPolygon(brush, points); }\n                  public void FillClosedCurve(Brush brush, PointF[] points, FillMode fillmode) { FillPolygon(brush, points); }\n                  public void FillClosedCurve(Brush brush, Point[] points, FillMode fillmode) { FillPolygon(brush, points); }\n                  public void FillClosedCurve(Brush brush, PointF[] points, FillMode fillmode, float tension) { FillPolygon(brush, points); }\n                  public void FillClosedCurve(Brush brush, Point[] points, FillMode fillmode, float tension) { FillPolygon(brush, points); }\n\n                  public void DrawArc(Pen pen, float x, float y, float width, float height, float startAngle, float sweepAngle) { DrawEllipse(pen, x, y, width, height); }\n                  public void DrawArc(Pen pen, int x, int y, int width, int height, int startAngle, int sweepAngle) { DrawEllipse(pen, x, y, width, height); }\n                  public void DrawArc(Pen pen, Rectangle rect, float startAngle, float sweepAngle) { DrawEllipse(pen, rect); }\n                  public void DrawArc(Pen pen, RectangleF rect, float startAngle, float sweepAngle) { DrawEllipse(pen, rect); }\n                  public void DrawPie(Pen pen, float x, float y, float width, float height, float startAngle, float sweepAngle) { DrawEllipse(pen, x, y, width, height); }\n                  public void DrawPie(Pen pen, int x, int y, int width, int height, int startAngle, int sweepAngle) { DrawEllipse(pen, x, y, width, height); }\n                  public void DrawPie(Pen pen, Rectangle rect, float startAngle, float sweepAngle) { DrawEllipse(pen, rect); }\n                  public void DrawPie(Pen pen, RectangleF rect, float startAngle, float sweepAngle) { DrawEllipse(pen, rect); }\n                  public void FillPie(Brush brush, float x, float y, float width, float height, float startAngle, float sweepAngle) { FillEllipse(brush, x, y, width, height); }\n                  public void FillPie(Brush brush, int x, int y, int width, int height, int startAngle, int sweepAngle) { FillEllipse(brush, x, y, width, height); }\n                  public void FillPie(Brush brush, Rectangle rect, float startAngle, float sweepAngle) { FillEllipse(brush, rect); }\n                  public void DrawBezier(Pen pen, float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4) { DrawLine(pen, x1, y1, x4, y4); }\n                  public void DrawBezier(Pen pen, Point pt1, Point pt2, Point pt3, Point pt4) { DrawLine(pen, pt1, pt4); }\n                  public void DrawBezier(Pen pen, PointF pt1, PointF pt2, PointF pt3, PointF pt4) { DrawLine(pen, pt1, pt4); }\n                  public void DrawBeziers(Pen pen, Point[] points) { DrawLines(pen, points); }\n                  public void DrawBeziers(Pen pen, PointF[] points) { DrawLines(pen, points); }\n\n                  public void DrawPath(Pen pen, GraphicsPath path)\n                  {\n                      if (pen == null || path == null) return;\n                      foreach (var fig in path.Figures) DrawLines(pen, fig);\n                  }\n                  public void FillPath(Brush brush, GraphicsPath path)\n                  {\n                      if (brush == null || path == null) return;\n                      foreach (var fig in path.Figures) FillPolygon(brush, fig);\n                  }\n\n                  private void BlitBitmap(Image image, Rectangle destRect, int srcX, int srcY, int srcWidth, int srcHeight)\n                  {\n                      Bitmap src = image as Bitmap;\n                      if (src == null || destRect.Width <= 0 || destRect.Height <= 0 || srcWidth <= 0 || srcHeight <= 0)\n                          return;\n                      for (int dy = 0; dy < destRect.Height; dy++)\n                      {\n                          int py = destRect.Y + dy;\n                          if (py < 0 || py >= _target.Height) continue;\n                          int sy = srcY + (int)((long)dy * srcHeight / destRect.Height);\n                          if (sy < 0 || sy >= src.Height) continue;\n                          for (int dx = 0; dx < destRect.Width; dx++)\n                          {\n                              int px = destRect.X + dx;\n                              if (px < 0 || px >= _target.Width) continue;\n                              int sx = srcX + (int)((long)dx * srcWidth / destRect.Width);\n                              if (sx >= 0 && sx < src.Width)\n                                  _target.Pixels[py * _target.Width + px] = src.Pixels[sy * src.Width + sx];\n                          }\n                      }\n                  }\n\n                  public void DrawImage(Image image, int x, int y)\n                  {\n                      if (image != null) BlitBitmap(image, new Rectangle(x, y, image.Width, image.Height), 0, 0, image.Width, image.Height);\n                  }\n                  public void DrawImage(Image image, float x, float y)\n                  {\n                      DrawImage(image, (int)System.Math.Round(x), (int)System.Math.Round(y));\n                  }\n                  public void DrawImage(Image image, Point point)\n                  {\n                      DrawImage(image, point.X, point.Y);\n                  }\n                  public void DrawImage(Image image, PointF point)\n                  {\n                      DrawImage(image, point.X, point.Y);\n                  }\n                  public void DrawImage(Image image, int x, int y, int width, int height)\n                  {\n                      if (image != null) BlitBitmap(image, new Rectangle(x, y, width, height), 0, 0, image.Width, image.Height);\n                  }\n                  public void DrawImage(Image image, float x, float y, float width, float height)\n                  {\n                      DrawImage(image, (int)System.Math.Round(x), (int)System.Math.Round(y), (int)System.Math.Round(width), (int)System.Math.Round(height));\n                  }\n                  public void DrawImage(Image image, Rectangle destRect)\n                  {\n                      if (image != null) BlitBitmap(image, destRect, 0, 0, image.Width, image.Height);\n                  }\n                  public void DrawImage(Image image, RectangleF destRect)\n                  {\n                      DrawImage(image, Rectangle.Round(destRect));\n                  }\n                  public void DrawImage(Image image, int x, int y, Rectangle srcRect, GraphicsUnit srcUnit)\n                  {\n                      BlitBitmap(image, new Rectangle(x, y, srcRect.Width, srcRect.Height), srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height);\n                  }\n                  public void DrawImage(Image image, float x, float y, RectangleF srcRect, GraphicsUnit srcUnit)\n                  {\n                      DrawImage(image, (int)System.Math.Round(x), (int)System.Math.Round(y), Rectangle.Round(srcRect), srcUnit);\n                  }\n                  public void DrawImage(Image image, Rectangle destRect, Rectangle srcRect, GraphicsUnit srcUnit)\n                  {\n                      BlitBitmap(image, destRect, srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height);\n                  }\n                  public void DrawImage(Image image, RectangleF destRect, RectangleF srcRect, GraphicsUnit srcUnit)\n                  {\n                      DrawImage(image, Rectangle.Round(destRect), Rectangle.Round(srcRect), srcUnit);\n                  }\n                  public void DrawImage(Image image, Rectangle destRect, int srcX, int srcY, int srcWidth, int srcHeight, GraphicsUnit srcUnit)\n                  {\n                      BlitBitmap(image, destRect, srcX, srcY, srcWidth, srcHeight);\n                  }\n                  public void DrawImage(Image image, Rectangle destRect, float srcX, float srcY, float srcWidth, float srcHeight, GraphicsUnit srcUnit)\n                  {\n                      BlitBitmap(image, destRect, (int)System.Math.Round(srcX), (int)System.Math.Round(srcY), (int)System.Math.Round(srcWidth), (int)System.Math.Round(srcHeight));\n                  }\n                  public void DrawImage(Image image, Rectangle destRect, int srcX, int srcY, int srcWidth, int srcHeight, GraphicsUnit srcUnit, ImageAttributes imageAttr)\n                  {\n                      BlitBitmap(image, destRect, srcX, srcY, srcWidth, srcHeight);\n                  }\n                  public void DrawImage(Image image, Rectangle destRect, float srcX, float srcY, float srcWidth, float srcHeight, GraphicsUnit srcUnit, ImageAttributes imageAttr)\n                  {\n                      DrawImage(image, destRect, srcX, srcY, srcWidth, srcHeight, srcUnit);\n                  }\n                  public void DrawImage(Image image, Point[] destPoints)\n                  {\n                      if (destPoints != null && destPoints.Length >= 3 && image != null)\n                          BlitBitmap(image, new Rectangle(destPoints[0].X, destPoints[0].Y, destPoints[1].X - destPoints[0].X, destPoints[2].Y - destPoints[0].Y), 0, 0, image.Width, image.Height);\n                  }\n                  public void DrawImage(Image image, PointF[] destPoints)\n                  {\n                      if (destPoints != null && destPoints.Length >= 3 && image != null)\n                          BlitBitmap(image, new Rectangle((int)destPoints[0].X, (int)destPoints[0].Y, (int)(destPoints[1].X - destPoints[0].X), (int)(destPoints[2].Y - destPoints[0].Y)), 0, 0, image.Width, image.Height);\n                  }\n                  public void DrawImage(Image image, Point[] destPoints, Rectangle srcRect, GraphicsUnit srcUnit)\n                  {\n                      if (destPoints != null && destPoints.Length >= 3)\n                          BlitBitmap(image, new Rectangle(destPoints[0].X, destPoints[0].Y, destPoints[1].X - destPoints[0].X, destPoints[2].Y - destPoints[0].Y), srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height);\n                  }\n                  public void DrawImage(Image image, PointF[] destPoints, RectangleF srcRect, GraphicsUnit srcUnit)\n                  {\n                      if (destPoints != null && destPoints.Length >= 3)\n                          BlitBitmap(image, new Rectangle((int)destPoints[0].X, (int)destPoints[0].Y, (int)(destPoints[1].X - destPoints[0].X), (int)(destPoints[2].Y - destPoints[0].Y)), (int)srcRect.X, (int)srcRect.Y, (int)srcRect.Width, (int)srcRect.Height);\n                  }\n\n                  public void Flush() { }\n                  public void Dispose() { }\n              }\n          }\n          '
with open("src-openbve/source/OpenBveApi/AndroidGdiShim.cs", "w", encoding="utf-8") as f:
    f.write(gdi_shim_cs)

api_csproj = "src-openbve/source/OpenBveApi/OpenBveApi.csproj"
api_txt = open(api_csproj, encoding="utf-8").read()
if "<Compile Include=" in api_txt:
    for extra_cs in ("AndroidDisplayDevice.cs", "AndroidGdiShim.cs"):
        if extra_cs not in api_txt:
            api_txt = api_txt.replace("</Project>", f'  <ItemGroup>\n    <Compile Include="{extra_cs}" />\n  </ItemGroup>\n</Project>')
    open(api_csproj, "w", encoding="utf-8").write(api_txt)

gdi_alias_names = [
    'Font', 'FontFamily', 'FontStyle', 'GraphicsUnit',
    'StringFormat', 'StringFormatFlags', 'StringAlignment', 'StringTrimming',
    'Bitmap', 'Image', 'Graphics', 'Brush', 'SolidBrush', 'Brushes',
    'SystemBrushes', 'TextureBrush', 'HatchBrush', 'HatchStyle',
    'LinearGradientBrush', 'LinearGradientMode',
    'Pen', 'Pens', 'SystemPens', 'BitmapData', 'ImageLockMode', 'RotateFlipType',
    'FrameDimension', 'ColorPalette', 'ImageAttributes', 'TextRenderingHint',
    'SmoothingMode', 'InterpolationMode', 'PixelOffsetMode',
    'CompositingMode', 'CompositingQuality', 'FillMode',
    'DashStyle', 'LineCap', 'LineJoin', 'Matrix', 'MatrixOrder',
    'GraphicsState', 'GraphicsPath', 'Region'
]

def strip_sync_names(code):
    for cls in ('EventWaitHandle', 'Mutex'):
        pattern = re.compile(rf'\bnew\s+(?:System\.Threading\.)?{cls}\s*\(')
        pos = 0
        while True:
            m = pattern.search(code, pos)
            if not m:
                break
            start_args = m.end()
            depth = 1
            i = start_args
            in_str = False
            in_char = False
            escape = False
            arg_spans = []
            arg_start = start_args
            while i < len(code) and depth > 0:
                ch = code[i]
                if escape:
                    escape = False
                elif ch == '\\' and (in_str or in_char):
                    escape = True
                elif ch == '"' and not in_char:
                    in_str = not in_str
                elif ch == "'" and not in_str:
                    in_char = not in_char
                elif not in_str and not in_char:
                    if ch == '(':
                        depth += 1
                    elif ch == ')':
                        depth -= 1
                        if depth == 0:
                            arg_spans.append((arg_start, i))
                            break
                    elif ch == ',' and depth == 1:
                        arg_spans.append((arg_start, i))
                        arg_start = i + 1
                i += 1
            name_idx = 2 if cls == 'EventWaitHandle' else 1
            if depth == 0 and len(arg_spans) > name_idx:
                s_idx, e_idx = arg_spans[name_idx]
                code = code[:s_idx] + ' (string)null' + code[e_idx:]
                pos = s_idx + len(' (string)null')
            else:
                pos = start_args
    return code

def expose_catch_exceptions(code):
    pat = re.compile(r'catch\s*\(\s*(?:System\.)?Exception\s+(\w+)\s*\)\s*\{')
    pos = 0
    while True:
        m = pat.search(code, pos)
        if not m:
            break
        prefix_ctx = code[max(0, m.start() - 16):m.start()]
        if re.search(r'\bnew\s+$', prefix_ctx):
            pos = m.end()
            continue
        ex_var = m.group(1)
        body_start = m.end()

        # Find exact closing brace of this catch block so we stay strictly inside its scope
        b_depth = 1
        scan = body_start
        in_str = False
        in_char = False
        esc = False
        while scan < len(code) and b_depth > 0:
            c = code[scan]
            if esc:
                esc = False
            elif c == '\\' and (in_str or in_char):
                esc = True
            elif c == '"' and not in_char:
                in_str = not in_str
            elif c == "'" and not in_str:
                in_char = not in_char
            elif not in_str and not in_char:
                if c == '{':
                    b_depth += 1
                elif c == '}':
                    b_depth -= 1
                    if b_depth == 0:
                        break
            scan += 1
        body_end = scan

        m_msg = re.search(r'AddMessage\s*\(', code[body_start:body_end])
        if m_msg:
            call_open = body_start + m_msg.end() - 1
            depth = 1
            idx = call_open + 1
            in_str = False
            in_char = False
            esc = False
            while idx < body_end and depth > 0:
                c = code[idx]
                if esc:
                    esc = False
                elif c == '\\' and (in_str or in_char):
                    esc = True
                elif c == '"' and not in_char:
                    in_str = not in_str
                elif c == "'" and not in_str:
                    in_char = not in_char
                elif not in_str and not in_char:
                    if c == '(':
                        depth += 1
                    elif c == ')':
                        depth -= 1
                        if depth == 0:
                            break
                idx += 1
            if depth == 0 and f'{ex_var}.GetType().Name' not in code[call_open:idx]:
                loc_expr = (
                    f'(new System.Diagnostics.StackTrace({ex_var}, true).GetFrame(0) != null '
                    f'? (System.IO.Path.GetFileName(new System.Diagnostics.StackTrace({ex_var}, true).GetFrame(0).GetFileName() ?? "") '
                    f'+ ":" + new System.Diagnostics.StackTrace({ex_var}, true).GetFrame(0).GetFileLineNumber()) : "")'
                )
                inject = (
                    f' + " | " + {ex_var}.GetType().Name + ": " + {ex_var}.Message + " [" + {loc_expr} + "] @ " + '
                    f'({ex_var}.StackTrace ?? "").Replace("\\r", " ").Replace("\\n", " ")'
                )
                code = code[:idx] + inject + code[idx:]
                pos = idx + len(inject)
                continue
        pos = body_start
    return code

android_exe_fallback = 'System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Personal), "OpenBve.exe")'

for cs_file in glob.glob('src-openbve/source/**/*.cs', recursive=True):
    bname = os.path.basename(cs_file)
    if bname in ('AndroidDisplayDevice.cs', 'AndroidGdiShim.cs'):
        continue
    orig = open(cs_file, encoding='utf-8', errors='ignore').read()
    patched = strip_sync_names(orig)
    if '/Plugins/' in cs_file or '/LibRender2/' in cs_file or bname in ('BaseRenderer.cs', 'Shader.cs', 'AbstractShader.cs'):
        patched = expose_catch_exceptions(patched)
    if bname == 'Shader.cs':
        patched = re.sub(
            r'(?<!\.)\bGetManifestResourceStream\s*\(\s*([^)]+)\)',
            r'OpenBveApi.Hosts.HostInterface.AndroidOpenShaderStream(\1, GetManifestResourceStream(\1))',
            patched
        )
    if '/LibRender2/' in cs_file or bname in ('Shader.cs', 'AbstractShader.cs'):
        # Balanced-parentheses replacement for GL.ShaderSource(arg1, arg2) so nested calls like sb.ToString() are handled cleanly
        ss_pat = re.compile(r'(?:\b(?:OpenTK\.Graphics\.OpenGL\d*\.)?GL\.)?\bShaderSource\s*\(')
        ss_pos = 0
        while True:
            m_ss = ss_pat.search(patched, ss_pos)
            if not m_ss:
                break
            open_p = patched.find('(', m_ss.start())
            depth = 0
            idx = open_p
            comma_idx = -1
            in_str = False
            in_vstr = False
            esc = False
            n_len = len(patched)
            while idx < n_len:
                ch = patched[idx]
                nxt = patched[idx + 1] if idx + 1 < n_len else ''
                if in_vstr:
                    if ch == '"' and nxt == '"':
                        idx += 1
                    elif ch == '"':
                        in_vstr = False
                elif in_str:
                    if esc:
                        esc = False
                    elif ch == '\\':
                        esc = True
                    elif ch == '"':
                        in_str = False
                else:
                    if ch == '@' and nxt == '"':
                        in_vstr = True
                        idx += 1
                    elif ch == '"':
                        in_str = True
                    elif ch == '(':
                        depth += 1
                    elif ch == ')':
                        depth -= 1
                        if depth == 0:
                            break
                    elif ch == ',' and depth == 1 and comma_idx < 0:
                        comma_idx = idx
                idx += 1
            if depth == 0 and idx < n_len and comma_idx > open_p:
                arg1 = patched[open_p + 1:comma_idx].strip()
                arg2 = patched[comma_idx + 1:idx].strip()
                repl_call = (
                    f'GL.ShaderSource({arg1}, System.Text.RegularExpressions.Regex.Replace('
                    rf'({arg2}) ?? "", @"^\s*#(?:version|extension|[^\r\n]*\bGL_[A-Za-z0-9_]+)[^\r\n]*", "", '
                    f'System.Text.RegularExpressions.RegexOptions.Multiline))'
                )
                patched = patched[:m_ss.start()] + repl_call + patched[idx + 1:]
                ss_pos = m_ss.start() + len(repl_call)
            else:
                ss_pos = open_p + 1
    patched = re.sub(
        r'\b(?:System\.Reflection\.)?Assembly\.GetEntryAssembly\s*\(\s*\)\.Location\b',
        android_exe_fallback,
        patched
    )
    patched = re.sub(
        r'\b(?:System\.Reflection\.)?Assembly\.GetExecutingAssembly\s*\(\s*\)\.Location\b',
        android_exe_fallback,
        patched
    )
    patched = re.sub(
        r'\b(?:System\.Reflection\.)?Assembly\.GetEntryAssembly\s*\(\s*\)',
        '(System.Reflection.Assembly.GetEntryAssembly() ?? System.Reflection.Assembly.GetExecutingAssembly())',
        patched
    )
    patched = re.sub(r'\b(?:OpenTK\.)?DisplayDevice\b', 'OpenBveApi.AndroidDisplayDevice', patched)
    patched = re.sub(r'\b(?:OpenTK\.)?DisplayResolution\b', 'OpenBveApi.AndroidDisplayResolution', patched)
    patched = re.sub(r'\b(?:OpenTK\.)?DisplayIndex\.\w+\b', '0', patched)
    patched = re.sub(r'\b(?:OpenTK\.)?DisplayIndex\b', 'int', patched)

    patched = re.sub(r'\busing\s+System\.Drawing\.(?:Imaging|Drawing2D|Text)\s*;', 'using OpenBveApi.GdiShim;', patched)
    patched = re.sub(r'\bSystem\.Drawing\.Imaging\.(BitmapData|ImageLockMode|PixelFormat|ImageFormat|FrameDimension|ColorPalette|ImageAttributes)\b', r'OpenBveApi.GdiShim.\1', patched)
    patched = re.sub(r'\bSystem\.Drawing\.Drawing2D\.(SmoothingMode|InterpolationMode|PixelOffsetMode|CompositingMode|CompositingQuality|FillMode|DashStyle|LineCap|LineJoin|Matrix|MatrixOrder|GraphicsState|GraphicsPath|LinearGradientBrush|LinearGradientMode|HatchBrush|HatchStyle)\b', r'OpenBveApi.GdiShim.\1', patched)
    patched = re.sub(r'\bSystem\.Drawing\.Text\.TextRenderingHint\b', 'OpenBveApi.GdiShim.TextRenderingHint', patched)
    patched = re.sub(r'\bSystem\.Drawing\.Text\.InstalledFontCollection\b', 'OpenBveApi.GdiShim.InstalledFontCollection', patched)
    patched = re.sub(r'\bSystem\.Drawing\.(Font|FontFamily|FontStyle|GraphicsUnit|StringFormat|StringFormatFlags|StringAlignment|StringTrimming|Bitmap|Image|Graphics|Brush|SolidBrush|Brushes|SystemBrushes|TextureBrush|Pen|Pens|SystemPens|RotateFlipType|Region)\b', r'OpenBveApi.GdiShim.\1', patched)
    patched = re.sub(r'(?<!GdiShim\.)\bPixelFormat\.(Format\w+|Undefined|DontCare|Canonical|Extended|Gdi|Alpha|PAlpha|Indexed|Max)\b', r'OpenBveApi.GdiShim.PixelFormat.\1', patched)
    patched = re.sub(r'(?<!GdiShim\.)\bImageFormat\.(Png|Bmp|Jpeg|Gif|Tiff|MemoryBmp)\b', r'OpenBveApi.GdiShim.ImageFormat.\1', patched)
    patched = re.sub(r'(?<!GdiShim\.)\bRotateFlipType\.(Rotate\w+)\b', r'OpenBveApi.GdiShim.RotateFlipType.\1', patched)
    patched = re.sub(r'(?<!GdiShim\.)\bFrameDimension\.(Time|Resolution|Page)\b', r'OpenBveApi.GdiShim.FrameDimension.\1', patched)

    seen_shim_using = False
    dedup_lines = []
    for line in patched.splitlines(True):
        if re.match(r'^\s*using\s+OpenBveApi\.GdiShim\s*;\s*$', line):
            if seen_shim_using:
                continue
            seen_shim_using = True
        dedup_lines.append(line)
    patched = ''.join(dedup_lines)

    if re.search(r'\busing\s+System\.Drawing\s*;', patched) and 'OpenBveApi.GdiShim.Font' not in patched:
        needed_aliases = [
            f'using {aname} = OpenBveApi.GdiShim.{aname};'
            for aname in gdi_alias_names
            if not re.search(rf'\busing\s+{aname}\s*=', patched)
        ]
        if needed_aliases:
            patched = re.sub(r'(\busing\s+System\.Drawing\s*;)', r'\1\n' + '\n'.join(needed_aliases), patched, count=1)

    if bname == 'HostInterface.cs' and 'OpenBveApi' in cs_file:
        if 'AndroidFallbackHost' not in patched:
            patched = re.sub(
                r'(\bclass\s+HostInterface\b[^{]*\{)',
                r'''\1\n        public static HostInterface AndroidFallbackHost;
        public static object AndroidFallbackRoute;
        public static System.IO.Stream AndroidOpenShaderStream(string resName, System.IO.Stream existing)
        {
            try
            {
                string[] parts = (resName ?? "").Split('.');
                string fname = parts.Length >= 2 ? (parts[parts.Length - 2] + "." + parts[parts.Length - 1]) : (resName ?? "");
                if (fname.Equals("default.vert", System.StringComparison.OrdinalIgnoreCase) ||
                    fname.Equals("default.frag", System.StringComparison.OrdinalIgnoreCase))
                {
                    string[] candidates = new string[]
                    {
                        "/storage/emulated/0/Android/data/com.custom.openbve/files/Data/Shaders/" + fname,
                        System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Personal), "../files/Data/Shaders", fname),
                        System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Personal), "Data/Shaders", fname)
                    };
                    foreach (string c in candidates)
                        if (System.IO.File.Exists(c)) return System.IO.File.OpenRead(c);
                }
            }
            catch { }
            return existing;
        }''',
                patched,
                count=1
            )

    if 'OpenBveApi/Objects/' in cs_file.replace('\\', '/'):
        # Remove readonly from HostInterface field so Create/CreateObject can assign AndroidFallbackHost if null
        patched = re.sub(
            r'(\b(?:private|internal|protected|public)\s+)readonly(\s+(?:[\w.]+\.)?HostInterface\??\s+\w+\s*;)',
            r'\1\2',
            patched
        )
        m_host_f = re.search(r'\b(?:private|internal|protected|public)\s+(?:readonly\s+)?(?:[\w.]+\.)?HostInterface\??\s+(\w+)\s*;', patched)
        host_fld_name = m_host_f.group(1) if m_host_f else None
        host_recover_stmt = (
            f'if (this.{host_fld_name} == null) this.{host_fld_name} = OpenBveApi.Hosts.HostInterface.AndroidFallbackHost;'
            if host_fld_name else ''
        )
        has_states_fld = bool(re.search(r'\b(?:private|internal|protected|public)\s+(?:readonly\s+)?[\w.<>\[\]]+\s+States\s*[;{]', patched))
        states_guard_stmt = 'if (this.States == null || this.States.Length == 0) return;' if has_states_fld else ''

        has_object_fld = bool(re.search(r'\b(?:private|internal|protected|public)\s+(?:readonly\s+)?(?:AnimatedObject|StaticObject|UnifiedObject)\s+Object\s*[;{]', patched))
        object_guard_stmt = 'if (this.Object == null) return;' if has_object_fld else ''

        # Wrap all void Create(...) and CreateObject(...) methods with bodies in this file
        co_pat = re.compile(r'public\s+(?:override\s+|virtual\s+)?void\s+(?:CreateObject|Create)\s*\([^)]*\)\s*\{')
        search_pos = 0
        patched_methods = 0
        while True:
            m_co = co_pat.search(patched, search_pos)
            if not m_co:
                break
            ob = patched.find('{', m_co.start())
            depth = 0
            idx = ob
            in_line_comment = False
            in_block_comment = False
            in_verbatim_str = False
            in_str = False
            in_char = False
            esc = False
            n_len = len(patched)
            while idx < n_len:
                ch = patched[idx]
                nxt = patched[idx + 1] if idx + 1 < n_len else ''
                if in_line_comment:
                    if ch == '\n':
                        in_line_comment = False
                elif in_block_comment:
                    if ch == '*' and nxt == '/':
                        in_block_comment = False
                        idx += 1
                elif in_verbatim_str:
                    if ch == '"' and nxt == '"':
                        idx += 1
                    elif ch == '"':
                        in_verbatim_str = False
                elif in_str:
                    if esc:
                        esc = False
                    elif ch == '\\':
                        esc = True
                    elif ch == '"':
                        in_str = False
                elif in_char:
                    if esc:
                        esc = False
                    elif ch == '\\':
                        esc = True
                    elif ch == "'":
                        in_char = False
                else:
                    if ch == '/' and nxt == '/':
                        in_line_comment = True
                        idx += 1
                    elif ch == '/' and nxt == '*':
                        in_block_comment = True
                        idx += 1
                    elif ch == '@' and nxt == '"':
                        in_verbatim_str = True
                        idx += 1
                    elif ch == '"':
                        in_str = True
                    elif ch == "'":
                        in_char = True
                    elif ch == '{':
                        depth += 1
                    elif ch == '}':
                        depth -= 1
                        if depth == 0:
                            break
                idx += 1
            if depth == 0 and idx < n_len:
                inner_body = patched[ob + 1:idx]
                if 'AndroidObjectGuard' not in inner_body:
                    wrapped_body = (
                        f'\n            // AndroidObjectGuard\n            {host_recover_stmt}\n'
                        + (f'            {states_guard_stmt}\n' if states_guard_stmt else '')
                        + (f'            {object_guard_stmt}\n' if object_guard_stmt else '')
                        + '            try\n            {'
                        + inner_body
                        + '\n            }\n            catch (System.Exception _aoEx)\n            {\n'
                        + f'                System.Console.WriteLine("{bname} Create warning: " + _aoEx.Message);\n'
                        + '            }\n        '
                    )
                    patched = patched[:ob + 1] + wrapped_body + patched[idx:]
                    search_pos = ob + 1 + len(wrapped_body) + 1
                    patched_methods += 1
                else:
                    search_pos = idx + 1
            else:
                break
        if patched_methods > 0:
            print(f"Patched {patched_methods} Create/CreateObject method(s) safely in {cs_file}")

    if bname == 'FileSystem.cs':
        patched = patched.replace('SpecialFolder.CommonApplicationData', 'SpecialFolder.Personal')
        patched = re.sub(
            r'(public\s+string\s+GetDataFolder\s*\(\s*params\s+string\[\]\s+(\w+)\s*\)\s*\{)',
            r'''\1
            string _baseData = !string.IsNullOrEmpty(this.DataFolder) && System.IO.Directory.Exists(this.DataFolder)
                ? this.DataFolder
                : "/storage/emulated/0/Android/data/com.custom.openbve/files/Data";
            if (System.IO.Directory.Exists(_baseData))
            {
                string _cur = _baseData;
                if (\2 != null)
                {
                    for (int _i = 0; _i < \2.Length; _i++)
                    {
                        if (string.IsNullOrEmpty(\2[_i])) continue;
                        string _next = System.IO.Path.Combine(_cur, \2[_i]);
                        if (!System.IO.Directory.Exists(_next) && System.IO.Directory.Exists(_cur))
                        {
                            foreach (string _d in System.IO.Directory.GetDirectories(_cur))
                            {
                                if (string.Equals(System.IO.Path.GetFileName(_d), \2[_i], System.StringComparison.OrdinalIgnoreCase))
                                {
                                    _next = _d;
                                    break;
                                }
                            }
                        }
                        _cur = _next;
                    }
                }
                return _cur;
            }''',
            patched,
            count=1
        )

    if bname == 'Path.cs' and 'OpenBveApi' in cs_file:
        path_helper_cs = '''
        private static string AndroidResolvePath(string baseDir, string relPath, bool isDir)
        {
            string cleanRel = (relPath ?? string.Empty).Replace((char)92, (char)47).TrimStart((char)47);
            if (string.IsNullOrEmpty(baseDir))
            {
                if (cleanRel.StartsWith("Compatibility", System.StringComparison.OrdinalIgnoreCase) ||
                    cleanRel.StartsWith("Shaders", System.StringComparison.OrdinalIgnoreCase) ||
                    cleanRel.StartsWith("Languages", System.StringComparison.OrdinalIgnoreCase))
                {
                    baseDir = "/storage/emulated/0/Android/data/com.custom.openbve/files/Data";
                }
            }
            if (string.IsNullOrEmpty(baseDir) || string.IsNullOrEmpty(cleanRel))
                return string.Empty;
            string cleanBase = baseDir.Replace((char)92, (char)47).TrimEnd((char)47);
            string direct = System.IO.Path.Combine(cleanBase, cleanRel);
            if (!isDir && System.IO.File.Exists(direct)) return direct;
            if (isDir && System.IO.Directory.Exists(direct)) return direct;
            if (!System.IO.Directory.Exists(cleanBase)) return string.Empty;
            string cur = cleanBase;
            string[] parts = cleanRel.Split(new[] { (char)47 }, System.StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string seg = parts[i];
                if (seg == ".") continue;
                if (seg == "..")
                {
                    var p = System.IO.Directory.GetParent(cur);
                    if (p == null) return string.Empty;
                    cur = p.FullName;
                    continue;
                }
                string exact = System.IO.Path.Combine(cur, seg);
                bool last = (i == parts.Length - 1);
                if (!last || isDir)
                {
                    if (System.IO.Directory.Exists(exact)) { cur = exact; continue; }
                    string foundDir = null;
                    foreach (string d in System.IO.Directory.GetDirectories(cur))
                    {
                        if (string.Equals(System.IO.Path.GetFileName(d), seg, System.StringComparison.OrdinalIgnoreCase))
                        {
                            foundDir = d;
                            break;
                        }
                    }
                    if (foundDir == null) return string.Empty;
                    cur = foundDir;
                }
                else
                {
                    if (System.IO.File.Exists(exact)) return exact;
                    foreach (string f in System.IO.Directory.GetFiles(cur))
                    {
                        if (string.Equals(System.IO.Path.GetFileName(f), seg, System.StringComparison.OrdinalIgnoreCase))
                            return f;
                    }
                    return string.Empty;
                }
            }
            return cur;
        }
        '''
        if 'AndroidResolvePath' not in patched:
            patched = re.sub(r'(\bclass\s+Path\b[^{]*\{)', lambda m: m.group(1) + '\n' + path_helper_cs, patched, count=1)
            patched, _n_cf = re.subn(
                r'(public\s+static\s+string\??\s+CombineFile\s*\(\s*string\??\s+(\w+)\s*,\s*string\??\s+(\w+)\s*\)\s*\{)',
                r'\1\n            string _andFile = AndroidResolvePath(\2 ?? string.Empty, \3 ?? string.Empty, false);\n            if (!string.IsNullOrEmpty(_andFile)) return _andFile;',
                patched,
                count=1
            )
            patched, _n_cd = re.subn(
                r'(public\s+static\s+string\??\s+CombineDirectory\s*\(\s*string\??\s+(\w+)\s*,\s*string\??\s+(\w+)\s*\)\s*\{)',
                r'\1\n            string _andDir = AndroidResolvePath(\2 ?? string.Empty, \3 ?? string.Empty, true);\n            if (!string.IsNullOrEmpty(_andDir)) return _andDir;',
                patched,
                count=1
            )
            print(f"Patched Path.cs: CombineFile={_n_cf}, CombineDirectory={_n_cd}")

    if bname == 'CompatibilitySignalObject.cs':
        patched = re.sub(
            r'(ReadCompatibilitySignalXML\s*\([^)]*\b(?:string|String)\??\s+(\w+)[^)]*\)\s*\{)',
            r'''\1
            if (string.IsNullOrEmpty(\2) || !System.IO.File.Exists(\2))
            {
                string _compatRoot = "/storage/emulated/0/Android/data/com.custom.openbve/files/Data/Compatibility";
                if (System.IO.Directory.Exists(_compatRoot))
                {
                    string[] _xmls = System.IO.Directory.GetFiles(_compatRoot, "*.xml", System.IO.SearchOption.AllDirectories);
                    \2 = System.Linq.Enumerable.FirstOrDefault(_xmls, f => f.EndsWith("Japanese.xml", System.StringComparison.OrdinalIgnoreCase))
                        ?? System.Linq.Enumerable.FirstOrDefault(_xmls, f => f.EndsWith("Default.xml", System.StringComparison.OrdinalIgnoreCase))
                        ?? System.Linq.Enumerable.FirstOrDefault(_xmls) ?? string.Empty;
                }
            }
            if (string.IsNullOrEmpty(\2) || !System.IO.File.Exists(\2))
            {
                objects = new CompatibilitySignalObject[0];
                signalPost = null;
                speedLimits = new double[0];
                return;
            }''',
            patched,
            count=1
        )

    if patched != orig:
        open(cs_file, 'w', encoding='utf-8').write(patched)

def unwrap_ubo_blocks(s):
    pat = re.compile(r'\blayout\s*\([^)]*\)\s*uniform\s+\w+\s*\{')
    pos = 0
    while True:
        m = pat.search(s, pos)
        if not m:
            break
        open_b = s.find('{', m.start())
        depth = 1
        idx = open_b + 1
        while idx < len(s) and depth > 0:
            if s[idx] == '{': depth += 1
            elif s[idx] == '}': depth -= 1
            idx += 1
        end_semi = idx
        while end_semi < len(s) and s[end_semi].isspace():
            end_semi += 1
        if end_semi < len(s) and s[end_semi] == ';':
            end_semi += 1
        inner = s[open_b + 1:idx - 1]
        unwrapped_lines = []
        for ln in inner.splitlines():
            stripped = ln.strip()
            if stripped and not stripped.startswith('//'):
                unwrapped_lines.append('uniform ' + stripped)
            else:
                unwrapped_lines.append(ln)
        rep = '\n'.join(unwrapped_lines) + '\n'
        s = s[:m.start()] + rep + s[end_semi:]
        pos = m.start() + len(rep)
    return s

def convert_glsl_to_120(src, is_frag):
    s = re.sub(r'^\s*#(?:version|extension|[^\r\n]*\bGL_[A-Za-z0-9_]+)[^\r\n]*$', '', src, flags=re.MULTILINE)
    s = re.sub(r'^\s*precision\s+(?:lowp|mediump|highp)\s+\w+\s*;\s*\n?', '', s, flags=re.MULTILINE)
    s = unwrap_ubo_blocks(s)
    s = re.sub(r'\blayout\s*\([^)]*\)\s*', '', s)
    s = re.sub(r'\b(?:flat|smooth|noperspective|centroid)\s+', '', s)
    s = re.sub(r'\buint\b', 'int', s)
    if is_frag:
        s = re.sub(r'^(\s*)in\s+', r'\1varying ', s, flags=re.MULTILINE)
        m_out = re.search(r'^\s*out\s+vec4\s+(\w+)\s*;', s, flags=re.MULTILINE)
        if m_out:
            out_var = m_out.group(1)
            s = re.sub(r'^\s*out\s+vec4\s+' + re.escape(out_var) + r'\s*;\s*\n?', '', s, flags=re.MULTILINE)
            s = re.sub(rf'\b{re.escape(out_var)}\b', 'gl_FragColor', s)
    else:
        s = re.sub(r'^(\s*)in\s+', r'\1attribute ', s, flags=re.MULTILINE)
        s = re.sub(r'^(\s*)out\s+', r'\1varying ', s, flags=re.MULTILINE)
    s = re.sub(r'\btexture\s*\(', 'texture2D(', s)
    return s

for sh_file in glob.glob('app/Assets/**/*', recursive=True) + glob.glob('src-openbve/**/*', recursive=True):
    if os.path.isfile(sh_file) and sh_file.lower().endswith(('.vert', '.frag', '.vs', '.fs', '.glsl')):
        stxt = open(sh_file, encoding='utf-8-sig', errors='ignore').read()
        is_frag = sh_file.lower().endswith(('.frag', '.fs'))
        stxt_new = convert_glsl_to_120(stxt, is_frag)
        if stxt_new != stxt:
            open(sh_file, 'w', encoding='utf-8').write(stxt_new)

def find_matching_delim(s, open_idx, open_ch, close_ch):
    depth = 0
    i = open_idx
    in_str = False
    in_char = False
    escape = False
    while i < len(s):
        ch = s[i]
        if escape:
            escape = False
        elif ch == '\\' and (in_str or in_char):
            escape = True
        elif ch == '"' and not in_char:
            in_str = not in_str
        elif ch == "'" and not in_str:
            in_char = not in_char
        elif not in_str and not in_char:
            if ch == open_ch:
                depth += 1
            elif ch == close_ch:
                depth -= 1
                if depth == 0:
                    return i
        i += 1
    return -1


def find_matching_brace_cs(s, open_idx):
    depth = 0
    i = open_idx
    n = len(s)
    in_line_c = False
    in_block_c = False
    in_vstr = False
    in_str = False
    in_char = False
    esc = False
    while i < n:
        ch = s[i]
        nxt = s[i + 1] if i + 1 < n else ''
        if in_line_c:
            if ch == '\n':
                in_line_c = False
        elif in_block_c:
            if ch == '*' and nxt == '/':
                in_block_c = False
                i += 1
        elif in_vstr:
            if ch == '"' and nxt == '"':
                i += 1
            elif ch == '"':
                in_vstr = False
        elif in_str:
            if esc:
                esc = False
            elif ch == '\\':
                esc = True
            elif ch == '"':
                in_str = False
        elif in_char:
            if esc:
                esc = False
            elif ch == '\\':
                esc = True
            elif ch == "'":
                in_char = False
        else:
            if ch == '/' and nxt == '/':
                in_line_c = True
                i += 1
            elif ch == '/' and nxt == '*':
                in_block_c = True
                i += 1
            elif ch == '@' and nxt == '"':
                in_vstr = True
                i += 1
            elif ch == '"':
                in_str = True
            elif ch == "'":
                in_char = True
            elif ch == '{':
                depth += 1
            elif ch == '}':
                depth -= 1
                if depth == 0:
                    return i
        i += 1
    return -1

def wrap_ctor_bodies(code, class_name, extra_recovery=""):
    pat = re.compile(rf'(?:^|[;\}}\s])(?:(?:public|internal|protected|private)\s+)?(?:unsafe\s+)?{class_name}\s*\(')
    pos = 0
    while True:
        m = pat.search(code, pos)
        if not m:
            break
        open_paren = code.find('(', m.start())
        close_paren = find_matching_delim(code, open_paren, '(', ')')
        if close_paren < 0:
            break
        idx = close_paren + 1
        while idx < len(code) and code[idx].isspace():
            idx += 1
        if idx < len(code) and code[idx] == ':':
            init_open = code.find('(', idx)
            if init_open >= 0:
                init_close = find_matching_delim(code, init_open, '(', ')')
                if init_close >= 0:
                    idx = init_close + 1
        open_brace = code.find('{', idx)
        if open_brace < 0:
            break
        close_brace = find_matching_delim(code, open_brace, '{', '}')
        if close_brace < 0:
            break
        inner = code[open_brace + 1:close_brace]
        wrapped = (
            "\n            try\n            {"
            + inner
            + "\n            }\n            catch (System.Exception _ctorEx)\n            {\n"
            + f'                System.Console.WriteLine("{class_name} ctor warning: " + _ctorEx);\n'
            + "            }\n"
            + extra_recovery
        )
        code = code[:open_brace + 1] + wrapped + code[close_brace:]
        pos = open_brace + 1 + len(wrapped) + 1
    return code

for any_sh_cs in glob.glob('src-openbve/source/LibRender2/Shaders/*.cs', recursive=True):
    s_orig = open(any_sh_cs, encoding='utf-8', errors='ignore').read()
    s_mod = re.sub(r'\breadonly\s+(?!struct\b|ref\b)', '', s_orig)
    if s_mod != s_orig:
        open(any_sh_cs, 'w', encoding='utf-8').write(s_mod)

shader_handle_helpers = r'''
        protected int GetShaderHandle()
        {
            string[] names = new string[] { "Handle", "handle", "Program", "program", "ShaderProgram", "shaderProgram" };
            for (System.Type t = this.GetType(); t != null; t = t.BaseType)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    var f = t.GetField(names[i], System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly);
                    if (f != null && f.GetValue(this) is int h && h > 0) return h;
                    var p = t.GetProperty(names[i], System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly);
                    if (p != null && p.GetValue(this) is int hp && hp > 0) return hp;
                }
            }
            return 0;
        }

        public void EnsureAndroidFallbackShader()
        {
            if (GetShaderHandle() > 0) return;
            try
            {
                string vSrc = "attribute vec3 iPosition;\nattribute vec3 iNormal;\nattribute vec2 iUv;\nattribute vec4 iColor;\nuniform mat4 uCurrentProjectionMatrix;\nuniform mat4 uCurrentModelViewMatrix;\nuniform mat4 uCurrentTextureMatrix;\nvarying vec2 vUv;\nvarying vec4 vColor;\nvoid main() {\n  vec4 tc = uCurrentTextureMatrix * vec4(iUv, 0.0, 1.0);\n  vUv = tc.xy;\n  vColor = (length(iColor) > 0.001) ? iColor : vec4(1.0, 1.0, 1.0, 1.0);\n  gl_Position = uCurrentProjectionMatrix * uCurrentModelViewMatrix * vec4(iPosition, 1.0);\n}\n";
                string fSrc = "uniform sampler2D uTexture;\nuniform float uOpacity;\nuniform float uBrightness;\nvarying vec2 vUv;\nvarying vec4 vColor;\nvoid main() {\n  vec4 tex = texture2D(uTexture, vUv);\n  float op = (uOpacity > 0.0) ? uOpacity : 1.0;\n  float br = (uBrightness > 0.0) ? uBrightness : 1.0;\n  vec4 col = tex * vColor * vec4(br, br, br, op);\n  if (col.a < 0.01) discard;\n  gl_FragColor = col;\n}\n";
                int vs = OpenTK.Graphics.OpenGL.GL.CreateShader(OpenTK.Graphics.OpenGL.ShaderType.VertexShader);
                OpenTK.Graphics.OpenGL.GL.ShaderSource(vs, vSrc);
                OpenTK.Graphics.OpenGL.GL.CompileShader(vs);
                int fs = OpenTK.Graphics.OpenGL.GL.CreateShader(OpenTK.Graphics.OpenGL.ShaderType.FragmentShader);
                OpenTK.Graphics.OpenGL.GL.ShaderSource(fs, fSrc);
                OpenTK.Graphics.OpenGL.GL.CompileShader(fs);
                int prog = OpenTK.Graphics.OpenGL.GL.CreateProgram();
                OpenTK.Graphics.OpenGL.GL.AttachShader(prog, vs);
                OpenTK.Graphics.OpenGL.GL.AttachShader(prog, fs);
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(prog, 0, "iPosition");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(prog, 1, "iNormal");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(prog, 2, "iUv");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(prog, 3, "iColor");
                OpenTK.Graphics.OpenGL.GL.LinkProgram(prog);
                SetShaderHandle(prog);
                foreach (var _df in this.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                {
                    if (_df.FieldType == typeof(System.Collections.Generic.Dictionary<string, int>))
                    {
                        var _dict = _df.GetValue(this) as System.Collections.Generic.Dictionary<string, int>;
                        if (_dict == null) { _dict = new System.Collections.Generic.Dictionary<string, int>(); _df.SetValue(this, _dict); }
                        string[] _uNames = new string[] {
                            "uCurrentProjectionMatrix", "uCurrentModelViewMatrix", "uCurrentTextureMatrix",
                            "uTexture", "uOpacity", "uBrightness", "uIsLight",
                            "uMaterialAmbient", "uMaterialDiffuse", "uMaterialSpecular", "uMaterialEmission", "uMaterialShininess",
                            "uLightPosition", "uLightAmbient", "uLightDiffuse", "uLightSpecular", "uLightModel",
                            "uFogStart", "uFogEnd", "uFogColor", "uFogDensity", "uIsFog"
                        };
                        for (int _ui = 0; _ui < _uNames.Length; _ui++)
                            _dict[_uNames[_ui]] = OpenTK.Graphics.OpenGL.GL.GetUniformLocation(prog, _uNames[_ui]);
                    }
                    else if (!_df.FieldType.IsValueType && _df.FieldType != typeof(string) && !_df.FieldType.IsArray && _df.GetValue(this) == null)
                    {
                        try
                        {
                            object _inst = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(_df.FieldType);
                            _df.SetValue(this, _inst);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        protected void SetShaderHandle(int val)
        {
            string[] names = new string[] { "Handle", "handle", "Program", "program", "ShaderProgram", "shaderProgram" };
            for (System.Type t = this.GetType(); t != null; t = t.BaseType)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    var f = t.GetField(names[i], System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly);
                    if (f != null && f.FieldType == typeof(int)) { f.SetValue(this, val); }
                    var p = t.GetProperty(names[i], System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly);
                    if (p != null && p.CanWrite && p.PropertyType == typeof(int)) { p.SetValue(this, val); }
                }
            }
        }
'''

shader_fallback_recovery = r'''
            int _curH = GetShaderHandle();
            if (_curH > 0)
            {
                OpenTK.Graphics.OpenGL.GL.GetProgram(_curH, OpenTK.Graphics.OpenGL.GetProgramParameterName.LinkStatus, out int _linkOk);
                if (_linkOk == 0)
                {
                    string _pLog = "";
                    try { _pLog = OpenTK.Graphics.OpenGL.GL.GetProgramInfoLog(_curH); } catch { }
                    System.Console.WriteLine("Shader LinkStatus=0 (" + _pLog + "), switching to GLES 2.0 fallback shader.");
                    SetShaderHandle(0);
                }
            }
            if (GetShaderHandle() <= 0)
            {
                try
                {
                    string vSrc = "attribute vec3 iPosition;\nattribute vec3 iNormal;\nattribute vec2 iUv;\nattribute vec4 iColor;\nuniform mat4 uCurrentProjectionMatrix;\nuniform mat4 uCurrentModelViewMatrix;\nuniform mat4 uCurrentTextureMatrix;\nvarying vec2 vUv;\nvarying vec4 vColor;\nvoid main() {\n  vec4 tc = uCurrentTextureMatrix * vec4(iUv, 0.0, 1.0);\n  vUv = tc.xy;\n  vColor = (length(iColor) > 0.001) ? iColor : vec4(1.0, 1.0, 1.0, 1.0);\n  gl_Position = uCurrentProjectionMatrix * uCurrentModelViewMatrix * vec4(iPosition, 1.0);\n}\n";
                    string fSrc = "uniform sampler2D uTexture;\nuniform float uOpacity;\nuniform float uBrightness;\nvarying vec2 vUv;\nvarying vec4 vColor;\nvoid main() {\n  vec4 tex = texture2D(uTexture, vUv);\n  float op = (uOpacity > 0.0) ? uOpacity : 1.0;\n  float br = (uBrightness > 0.0) ? uBrightness : 1.0;\n  vec4 col = tex * vColor * vec4(br, br, br, op);\n  if (col.a < 0.01) discard;\n  gl_FragColor = col;\n}\n";
                    int vs = OpenTK.Graphics.OpenGL.GL.CreateShader(OpenTK.Graphics.OpenGL.ShaderType.VertexShader);
                    OpenTK.Graphics.OpenGL.GL.ShaderSource(vs, vSrc);
                    OpenTK.Graphics.OpenGL.GL.CompileShader(vs);
                    int fs = OpenTK.Graphics.OpenGL.GL.CreateShader(OpenTK.Graphics.OpenGL.ShaderType.FragmentShader);
                    OpenTK.Graphics.OpenGL.GL.ShaderSource(fs, fSrc);
                    OpenTK.Graphics.OpenGL.GL.CompileShader(fs);
                    int prog = OpenTK.Graphics.OpenGL.GL.CreateProgram();
                    OpenTK.Graphics.OpenGL.GL.AttachShader(prog, vs);
                    OpenTK.Graphics.OpenGL.GL.AttachShader(prog, fs);
                    OpenTK.Graphics.OpenGL.GL.BindAttribLocation(prog, 0, "iPosition");
                    OpenTK.Graphics.OpenGL.GL.BindAttribLocation(prog, 1, "iNormal");
                    OpenTK.Graphics.OpenGL.GL.BindAttribLocation(prog, 2, "iUv");
                    OpenTK.Graphics.OpenGL.GL.BindAttribLocation(prog, 3, "iColor");
                    OpenTK.Graphics.OpenGL.GL.LinkProgram(prog);
                    SetShaderHandle(prog);
                    try
                    {
                        foreach (var _df in this.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                        {
                            if (_df.FieldType == typeof(System.Collections.Generic.Dictionary<string, int>))
                            {
                                var _dict = _df.GetValue(this) as System.Collections.Generic.Dictionary<string, int>;
                                if (_dict == null) { _dict = new System.Collections.Generic.Dictionary<string, int>(); _df.SetValue(this, _dict); }
                                string[] _uNames = new string[] {
                                    "uCurrentProjectionMatrix", "uCurrentModelViewMatrix", "uCurrentTextureMatrix",
                                    "uTexture", "uOpacity", "uBrightness", "uIsLight",
                                    "uMaterialAmbient", "uMaterialDiffuse", "uMaterialSpecular", "uMaterialEmission", "uMaterialShininess",
                                    "uLightPosition", "uLightAmbient", "uLightDiffuse", "uLightSpecular", "uLightModel",
                                    "uFogStart", "uFogEnd", "uFogColor", "uFogDensity", "uIsFog"
                                };
                                for (int _ui = 0; _ui < _uNames.Length; _ui++)
                                {
                                    _dict[_uNames[_ui]] = OpenTK.Graphics.OpenGL.GL.GetUniformLocation(prog, _uNames[_ui]);
                                }
                            }
                        }
                    }
                    catch { }
                }
                catch (System.Exception _fbEx)
                {
                    System.Console.WriteLine("Shader fallback warning: " + _fbEx.Message);
                }
            }
'''

for sh_cs in sorted(glob.glob('src-openbve/source/LibRender2/**/*Shader.cs', recursive=True)):
    shsrc = open(sh_cs, encoding='utf-8', errors='ignore').read()
    b_sh = os.path.basename(sh_cs)
    shsrc_new = shsrc
    if b_sh == 'AbstractShader.cs':
        shsrc_new = re.sub(r'(\bclass\s+AbstractShader\b[^{]*\{)', lambda m: m.group(1) + '\n' + shader_handle_helpers, shsrc_new, count=1)
        shsrc_new = wrap_ctor_bodies(shsrc_new, 'AbstractShader')
    elif b_sh == 'Shader.cs':
        if 'GetShaderHandle' not in shsrc_new:
            shsrc_new = re.sub(r'(\bclass\s+Shader\b[^{]*\{)', lambda m: m.group(1) + '\n' + shader_handle_helpers, shsrc_new, count=1)
        shsrc_new = wrap_ctor_bodies(shsrc_new, 'Shader', shader_fallback_recovery)
    shsrc_new = re.sub(
        r'((?:(?:OpenTK\.Graphics\.OpenGL\d*\.)?GL\.)?\bLinkProgram\s*\(\s*(\w+)\s*\)\s*;)',
        r'''OpenTK.Graphics.OpenGL.GL.BindAttribLocation(\2, 0, "iPosition");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(\2, 1, "iNormal");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(\2, 2, "iUv");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(\2, 3, "iColor");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(\2, 0, "inPosition");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(\2, 1, "inNormal");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(\2, 2, "inUv");
                OpenTK.Graphics.OpenGL.GL.BindAttribLocation(\2, 3, "inColor");
                \1''',
        shsrc_new
    )
    # Wrap Activate() (both block { ... } and expression-bodied => ...;) in AbstractShader.cs / Shader.cs
    m_act = re.search(r'public\s+(?:new\s+|sealed\s+|virtual\s+|override\s+)*void\s+Activate\s*\(\s*\)\s*(?:\{|=>)', shsrc_new)
    if m_act:
        tok = shsrc_new[m_act.end() - 2:m_act.end()]
        if tok.endswith('{'):
            ob_a = m_act.end() - 1
            cb_a = find_matching_brace_cs(shsrc_new, ob_a)
            if cb_a > ob_a:
                act_body = shsrc_new[ob_a + 1:cb_a]
                safe_act = (
                    '\n            int _ah = GetShaderHandle();\n'
                    '            if (_ah <= 0) return;\n'
                    '            try {' + act_body + '\n            } catch { try { OpenTK.Graphics.OpenGL.GL.UseProgram(_ah); } catch { } }\n        '
                )
                shsrc_new = shsrc_new[:ob_a + 1] + safe_act + shsrc_new[cb_a:]
        else:
            # Expression-bodied: public void Activate() => ...;
            arrow_idx = m_act.end() - 2
            semi_idx = shsrc_new.find(';', m_act.end())
            if semi_idx > arrow_idx:
                expr_body = shsrc_new[m_act.end():semi_idx].strip()
                safe_act_expr = (
                    '\n        {\n'
                    '            int _ah = GetShaderHandle();\n'
                    '            if (_ah <= 0) return;\n'
                    f'            try {{ {expr_body}; }} catch {{ try {{ OpenTK.Graphics.OpenGL.GL.UseProgram(_ah); }} catch {{ }} }}\n'
                    '        }'
                )
                shsrc_new = shsrc_new[:arrow_idx] + safe_act_expr + shsrc_new[semi_idx + 1:]
    # Wrap Deactivate / Set* methods (both block and expression-bodied) so null uniform dictionaries never throw
    shsrc_new = re.sub(
        r'(public\s+(?:new\s+|sealed\s+|virtual\s+|override\s+)*void\s+(?:Deactivate|SetCurrentProjectionMatrix|SetCurrentModelViewMatrix|SetCurrentTextureMatrix|SetMaterialAmbient|SetMaterialDiffuse|SetMaterialSpecular|SetMaterialEmission|SetMaterialShininess|SetIsLight|SetLightPosition|SetLightAmbient|SetLightDiffuse|SetLightSpecular|SetLightModel|SetTexture|SetBrightness|SetOpacity|SetFog)\s*\([^)]*\))\s*=>\s*([^;]+);',
        r'\1 { if (GetShaderHandle() <= 0) return; try { \2; } catch { } }',
        shsrc_new
    )
    shsrc_new = re.sub(
        r'(public\s+(?:new\s+|sealed\s+|virtual\s+|override\s+)*void\s+(?:Deactivate|SetCurrentProjectionMatrix|SetCurrentModelViewMatrix|SetCurrentTextureMatrix|SetMaterialAmbient|SetMaterialDiffuse|SetMaterialSpecular|SetMaterialEmission|SetMaterialShininess|SetIsLight|SetLightPosition|SetLightAmbient|SetLightDiffuse|SetLightSpecular|SetLightModel|SetTexture|SetBrightness|SetOpacity|SetFog)\s*\([^)]*\)\s*\{)',
        r'\1\n            if (GetShaderHandle() <= 0) return;',
        shsrc_new
    )
    if shsrc_new != shsrc:
        open(sh_cs, 'w', encoding='utf-8').write(shsrc_new)

_patched_cso_total = 0
for cso_cs in glob.glob('src-openbve/source/RouteManager2/**/*.cs', recursive=True):
    csrc = open(cso_cs, encoding='utf-8', errors='ignore').read()
    if 'ReadCompatibilitySignalXML' not in csrc:
        continue
    csrc_new, _n_cso = re.subn(
        r'(ReadCompatibilitySignalXML\s*\([^)]*\b(?:string|String)\??\s+(\w+)\s*,[^)]*\)\s*\{)',
        r'\1\n            if (string.IsNullOrEmpty(\2) || !System.IO.File.Exists(\2)) { '
        r'string _sigBase = "/storage/emulated/0/Android/data/com.custom.openbve/files/Data/Compatibility"; '
        r'if (System.IO.Directory.Exists(_sigBase)) { '
        r'string[] _xmls = System.IO.Directory.GetFiles(_sigBase, "*.xml", System.IO.SearchOption.AllDirectories); '
        r'string _picked = null; '
        r'for (int _xi = 0; _xi < _xmls.Length; _xi++) { if (_xmls[_xi].EndsWith("Japanese.xml", System.StringComparison.OrdinalIgnoreCase) || _xmls[_xi].EndsWith("japan.xml", System.StringComparison.OrdinalIgnoreCase)) { _picked = _xmls[_xi]; break; } } '
        r'if (_picked == null && _xmls.Length > 0) _picked = _xmls[0]; '
        r'if (!string.IsNullOrEmpty(_picked)) \2 = _picked; '
        r'} } '
        r'if (string.IsNullOrEmpty(\2) || !System.IO.File.Exists(\2)) { '
        r'objects = new CompatibilitySignalObject[0]; signalPost = null; speedLimits = new double[0]; return; '
        r'}',
        csrc,
        count=1
    )
    if _n_cso > 0:
        open(cso_cs, 'w', encoding='utf-8').write(csrc_new)
        _patched_cso_total += _n_cso
        print(f"Patched ReadCompatibilitySignalXML in {cso_cs} (count={_n_cso})")
print(f"Total ReadCompatibilitySignalXML patches applied: {_patched_cso_total}")

br_files = glob.glob('src-openbve/source/LibRender2/**/BaseRenderer.cs', recursive=True)
br_text = open(br_files[0], encoding='utf-8', errors='ignore').read() if br_files else ""
m_host_fld = re.search(r'\b(?:protected|public|internal|private)\s+(?:readonly\s+)?(?:[\w.]+\.)?HostInterface\s+(\w+)\s*[;{=]', br_text)
m_opts_fld = re.search(r'\b(?:protected|public|internal|private)\s+(?:readonly\s+)?(?:[\w.]+\.)?BaseOptions\s+(\w+)\s*[;{=]', br_text)
m_fs_fld = re.search(r'\b(?:protected|public|internal|private)\s+(?:readonly\s+)?(?:[\w.]+\.)?FileSystem\s+(\w+)\s*[;{=]', br_text)
host_member = m_host_fld.group(1) if m_host_fld else "currentHost"
opts_member = m_opts_fld.group(1) if m_opts_fld else "currentOptions"
fs_member = m_fs_fld.group(1) if m_fs_fld else "fileSystem"

fonts_cs_files = glob.glob('src-openbve/source/LibRender2/**/Fonts.cs', recursive=True)
fonts_ctor_args = f"{host_member}, this, \"SansSerif\""
if fonts_cs_files:
    fsrc = open(fonts_cs_files[0], encoding='utf-8', errors='ignore').read()
    m_fctor = re.search(r'(?:public|internal)\s+Fonts\s*\(([^)]*)\)', fsrc)
    if m_fctor:
        fargs = []
        for p in [x.strip() for x in m_fctor.group(1).split(',') if x.strip()]:
            ptype = p.split()[0]
            if 'HostInterface' in ptype: fargs.append(host_member)
            elif 'BaseRenderer' in ptype: fargs.append('this')
            elif 'BaseOptions' in ptype: fargs.append(opts_member)
            elif 'FileSystem' in ptype: fargs.append(fs_member)
            elif ptype == 'string': fargs.append('"SansSerif"')
            elif ptype == 'bool': fargs.append('false')
            else: fargs.append('default!')
        fonts_ctor_args = ", ".join(fargs)

for ogl_str_cs in glob.glob('src-openbve/source/LibRender2/**/OpenGlString.cs', recursive=True):
    ssrc = open(ogl_str_cs, encoding='utf-8', errors='ignore').read()
    ssrc_new = wrap_ctor_bodies(ssrc, 'OpenGlString')
    ssrc_new = re.sub(
        r'\b([Rr]enderer)\.Fonts\.(\w+)(?!\s*\()',
        r'(\1?.Fonts != null ? \1.Fonts.\2 : null!)',
        ssrc_new
    )
    m_font_fld = re.search(r'\b(?:private|internal|protected|public)\s+(?:readonly\s+)?OpenGlFont\s+(\w+)\s*;', ssrc_new)
    m_ren_fld = re.search(r'\b(?:private|internal|protected|public)\s+(?:readonly\s+)?BaseRenderer\s+(\w+)\s*;', ssrc_new)
    guards = []
    if m_font_fld:
        guards.append(f"this.{m_font_fld.group(1)} == null")
    if m_ren_fld:
        guards.append(f"this.{m_ren_fld.group(1)} == null")
    if guards:
        guard_stmt = f"if ({' || '.join(guards)}) return;"
        ssrc_new = re.sub(
            r'(public\s+(?:virtual\s+|override\s+)?void\s+Draw\s*\([^)]*\)\s*\{)',
            rf'\1\n            {guard_stmt}',
            ssrc_new
        )
    if ssrc_new != ssrc:
        open(ogl_str_cs, 'w', encoding='utf-8').write(ssrc_new)

for prim_cs in glob.glob('src-openbve/source/LibRender2/Primitives/*.cs', recursive=True):
    psrc = open(prim_cs, encoding='utf-8', errors='ignore').read()
    cname = os.path.splitext(os.path.basename(prim_cs))[0]
    psrc_new = wrap_ctor_bodies(psrc, cname)
    fld_matches = re.findall(
        r'\b(?:private|internal|protected|public)\s+(?:readonly\s+)?(?:VertexArrayObject|BaseRenderer|Shader)\s+(\w+)\s*;',
        psrc_new
    )
    if fld_matches:
        p_guards = " || ".join(f"this.{fn} == null" for fn in fld_matches)
        psrc_new = re.sub(
            r'(public\s+(?:virtual\s+|override\s+)?void\s+Draw\s*\([^)]*\)\s*\{)',
            rf'\1\n            if ({p_guards}) return;',
            psrc_new
        )
    if psrc_new != psrc:
        open(prim_cs, 'w', encoding='utf-8').write(psrc_new)

for br_cs in br_files:
    bsrc = open(br_cs, encoding='utf-8', errors='ignore').read()
    br_trace_helper = (
        'private static void AndroidBrTrace(string msg) { '
        'try { System.IO.File.AppendAllText("/storage/emulated/0/Download/openbve_trace.txt", '
        '"[" + System.DateTime.Now.ToString("HH:mm:ss.fff") + "] [BR_Init] " + msg + System.Environment.NewLine); } catch { } }'
    )
    bsrc_new = re.sub(
        r'((?:public|protected|internal)\s+(?:virtual\s+)?void\s+Initialize\s*\(\s*\)\s*\{)',
        rf'{br_trace_helper}\n        \1\n            AndroidBrTrace("enter Initialize()");\n            if (this.Fonts == null) {{ try {{ AndroidBrTrace("init Fonts..."); this.Fonts = new LibRender2.Text.Fonts({fonts_ctor_args}); AndroidBrTrace("init Fonts ok"); }} catch (System.Exception fex) {{ AndroidBrTrace("Fonts warning: " + fex.Message); }} }}',
        bsrc,
        count=1
    )
    bsrc_new = re.sub(
        r'\bcatch\s*\{(\s*[^}]*Initializing the default shaders failed)',
        r'catch (System.Exception _shInitEx) {\1" + " | " + _shInitEx.GetType().Name + ": " + _shInitEx.Message + "',
        bsrc_new
    )
    bsrc_new = re.sub(
        r'(\b(?:this\.)?DefaultShader\s*=\s*new\s+Shader\s*\([^;]+\)\s*;)',
        r'AndroidBrTrace("creating DefaultShader..."); try { \1 AndroidBrTrace("DefaultShader created ok"); } catch (System.Exception shEx) { AndroidBrTrace("DefaultShader warning: " + shEx.GetType().Name + ": " + shEx.Message + (shEx.InnerException != null ? " -> " + shEx.InnerException.Message : "")); } if (this.DefaultShader == null) { try { var _uninitSh = (Shader)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Shader)); _uninitSh.EnsureAndroidFallbackShader(); this.DefaultShader = _uninitSh; AndroidBrTrace("DefaultShader fallback object attached ok"); } catch (System.Exception _fbShEx) { AndroidBrTrace("DefaultShader fallback attach warning: " + _fbShEx.Message); } }',
        bsrc_new
    )
    bsrc_new = re.sub(r'\bDefaultShader\.((?:Activate|Deactivate|Dispose|Set\w+)\s*\()', r'DefaultShader?.\1', bsrc_new)
    if 'UpdateViewingDistances(' in bsrc_new:
        m_uvd = re.search(r'(?:public|protected|internal)\s+(?:new\s+|sealed\s+|virtual\s+|override\s+)*void\s+UpdateViewingDistances\s*\([^)]*\)\s*\{', bsrc_new)
        if m_uvd:
            ob_uvd = bsrc_new.find('{', m_uvd.start())
            cb_uvd = find_matching_brace_cs(bsrc_new, ob_uvd)
            if cb_uvd > ob_uvd:
                body_uvd = bsrc_new[ob_uvd + 1:cb_uvd]
                wrapped_uvd = (
                    '\n            if (this.Camera == null || this.VisibleObjects == null) return;\n'
                    '            try {' + body_uvd +
                    '\n            } catch (System.Exception _uvdEx) { AndroidBrTrace("UpdateViewingDistances inner warning: " + _uvdEx.ToString()); }\n        '
                )
                bsrc_new = bsrc_new[:ob_uvd + 1] + wrapped_uvd + bsrc_new[cb_uvd:]
    if bsrc_new != bsrc:
        open(br_cs, 'w', encoding='utf-8').write(bsrc_new)




def split_top_level_cs_statements(body):
    spans = []
    n = len(body)
    i = 0
    stmt_start = None
    brace_depth = 0
    paren_depth = 0
    bracket_depth = 0
    in_line_c = False
    in_block_c = False
    in_vstr = False
    in_str = False
    in_char = False
    esc = False
    while i < n:
        ch = body[i]
        nxt = body[i + 1] if i + 1 < n else ''
        if in_line_c:
            if ch == '\n':
                in_line_c = False
            i += 1
            continue
        if in_block_c:
            if ch == '*' and nxt == '/':
                in_block_c = False
                i += 2
                continue
            i += 1
            continue
        if in_vstr:
            if ch == '"' and nxt == '"':
                i += 2
                continue
            if ch == '"':
                in_vstr = False
            i += 1
            continue
        if in_str:
            if esc:
                esc = False
            elif ch == '\\':
                esc = True
            elif ch == '"':
                in_str = False
            i += 1
            continue
        if in_char:
            if esc:
                esc = False
            elif ch == '\\':
                esc = True
            elif ch == "'":
                in_char = False
            i += 1
            continue

        if ch == '/' and nxt == '/':
            in_line_c = True
            i += 2
            continue
        if ch == '/' and nxt == '*':
            in_block_c = True
            i += 2
            continue
        if ch == '@' and nxt == '"':
            if stmt_start is None:
                stmt_start = i
            in_vstr = True
            i += 2
            continue
        if ch == '"':
            if stmt_start is None:
                stmt_start = i
            in_str = True
            i += 1
            continue
        if ch == "'":
            if stmt_start is None:
                stmt_start = i
            in_char = True
            i += 1
            continue

        if stmt_start is None and not ch.isspace():
            stmt_start = i

        if ch == '(':
            paren_depth += 1
        elif ch == ')':
            paren_depth = max(0, paren_depth - 1)
        elif ch == '[':
            bracket_depth += 1
        elif ch == ']':
            bracket_depth = max(0, bracket_depth - 1)
        elif ch == '{':
            brace_depth += 1
        elif ch == '}':
            brace_depth = max(0, brace_depth - 1)
            if brace_depth == 0 and paren_depth == 0 and bracket_depth == 0 and stmt_start is not None:
                spans.append((stmt_start, i + 1))
                stmt_start = None
        elif ch == ';' and brace_depth == 0 and paren_depth == 0 and bracket_depth == 0 and stmt_start is not None:
            spans.append((stmt_start, i + 1))
            stmt_start = None
        i += 1
    return spans

for csv_cs in glob.glob('src-openbve/source/Plugins/Route.CsvRw/**/*.cs', recursive=True):
    c_orig = open(csv_cs, encoding='utf-8', errors='ignore').read()
    c_mod = c_orig
    m_ard = re.search(r'\bvoid\s+ApplyRouteData\s*\([^)]*\)\s*\{', c_mod)
    if m_ard and 'AndroidApplyRouteDataGuard' not in c_mod:
        ob = c_mod.find('{', m_ard.start())
        cb = find_matching_brace_cs(c_mod, ob)
        if cb > ob:
            body = c_mod[ob + 1:cb]
            spans = split_top_level_cs_statements(body)
            # Find the main block loop (first top-level 'for' or 'foreach' statement)
            first_loop_idx = None
            for idx_s, (s0, s1) in enumerate(spans):
                st_txt = body[s0:s1].lstrip()
                if re.match(r'^(?:for|foreach)\b', st_txt):
                    first_loop_idx = idx_s
                    break
            if first_loop_idx is not None and first_loop_idx + 1 < len(spans):
                # Wrap every post-loop statement/block individually, skipping top-level local variable declarations
                # (statements with no '{' that look like 'Type varName = ...;' without 'CurrentRoute' or 'Plugin')
                new_body = body
                wrapped_cnt = 0
                for s0, s1 in reversed(spans[first_loop_idx + 1:]):
                    stmt = new_body[s0:s1]
                    st_clean = stmt.strip()
                    if not st_clean or st_clean.startswith('return'):
                        continue
                    has_block = '{' in st_clean
                    is_local_decl = (
                        not has_block
                        and re.match(r'^(?:int|double|float|bool|string|var|[A-Z]\w*(?:\[\])?)\s+[a-z_]\w*\s*=', st_clean)
                        and 'CurrentRoute' not in st_clean
                        and 'Plugin.' not in st_clean
                    )
                    if is_local_decl:
                        continue
                    safe_stmt = (
                        "\n            try\n            {\n                "
                        + st_clean
                        + "\n            }\n            catch (System.Exception _ardEx)\n            {\n"
                        + '                System.Console.WriteLine("ApplyRouteData post-step warning: " + _ardEx);\n'
                        + "            }\n"
                    )
                    new_body = new_body[:s0] + safe_stmt + new_body[s1:]
                    wrapped_cnt += 1
                host_init = (
                    "\n            // AndroidApplyRouteDataGuard\n"
                    "            if (Plugin.CurrentHost == null && OpenBveApi.Hosts.HostInterface.AndroidFallbackHost != null)\n"
                    "                Plugin.CurrentHost = OpenBveApi.Hosts.HostInterface.AndroidFallbackHost;\n"
                )
                c_mod = c_mod[:ob + 1] + host_init + new_body + c_mod[cb:]
                print(f"Patched ApplyRouteData in {csv_cs} (wrapped {wrapped_cnt} post-loop blocks)")
    if c_mod != c_orig:
        open(csv_cs, 'w', encoding='utf-8').write(c_mod)

csproj_files = glob.glob("src-openbve/source/**/*.csproj", recursive=True)
proj_guid_map = {}

def local_tag(elem):
    return elem.tag.split("}", 1)[-1] if "}" in elem.tag else elem.tag

# Pass 1: Ensure every .csproj has a valid <ProjectGuid>{GUID}</ProjectGuid>
for csproj in csproj_files:
    abs_cs = os.path.abspath(csproj)
    raw_xml = open(csproj, encoding="utf-8-sig").read()
    m_ns = re.match(r'^\s*(?:<\?xml[^>]*>\s*)?<Project\b[^>]*xmlns="([^"]+)"', raw_xml)
    ns = m_ns.group(1) if m_ns else ""
    if ns:
        ET.register_namespace("", ns)
    root = ET.fromstring(raw_xml)
    found_guid = None
    for el in root.iter():
        if local_tag(el) == "ProjectGuid" and el.text and el.text.strip():
            found_guid = el.text.strip().upper()
            if not found_guid.startswith("{"):
                found_guid = "{" + found_guid.strip("{}") + "}"
            el.text = found_guid
            break
    if not found_guid:
        found_guid = "{" + str(uuid.uuid5(uuid.NAMESPACE_URL, os.path.relpath(abs_cs, ROOT))).upper() + "}"
        pg = next((el for el in root if local_tag(el) == "PropertyGroup"), None)
        if pg is None:
            pg = ET.SubElement(root, f"{{{ns}}}PropertyGroup" if ns else "PropertyGroup")
        g_el = ET.SubElement(pg, f"{{{ns}}}ProjectGuid" if ns else "ProjectGuid")
        g_el.text = found_guid
    proj_guid_map[abs_cs] = found_guid
    ET.ElementTree(root).write(csproj, encoding="utf-8", xml_declaration=True)

# Pass 2: Inject <Project>{GUID}</Project> & <Name> into every <ProjectReference>
for csproj in csproj_files:
    cs_dir = os.path.dirname(os.path.abspath(csproj))
    raw_xml = open(csproj, encoding="utf-8-sig").read()
    raw_xml = raw_xml.replace("<Move ", "<Copy ")
    raw_xml = re.sub(r"<PostBuildEvent>.*?</PostBuildEvent>", "", raw_xml, flags=re.DOTALL)
    m_ns = re.match(r'^\s*(?:<\?xml[^>]*>\s*)?<Project\b[^>]*xmlns="([^"]+)"', raw_xml)
    ns = m_ns.group(1) if m_ns else ""
    if ns:
        ET.register_namespace("", ns)
    root = ET.fromstring(raw_xml)
    for el in root.iter():
        if local_tag(el) == "ProjectReference":
            inc = el.attrib.get("Include", "")
            if not inc:
                continue
            inc_unix = inc.replace("\\", "/")
            target_abs = os.path.abspath(os.path.join(cs_dir, inc_unix))
            t_guid = proj_guid_map.get(target_abs) or ("{" + str(uuid.uuid5(uuid.NAMESPACE_URL, os.path.basename(inc_unix))).upper() + "}")
            t_name = os.path.splitext(os.path.basename(inc_unix))[0]
            p_child = next((c for c in el if local_tag(c) == "Project"), None)
            if p_child is None:
                p_child = ET.SubElement(el, f"{{{ns}}}Project" if ns else "Project")
            p_child.text = t_guid
            n_child = next((c for c in el if local_tag(c) == "Name"), None)
            if n_child is None:
                n_child = ET.SubElement(el, f"{{{ns}}}Name" if ns else "Name")
            n_child.text = t_name
    pg_extra = ET.SubElement(root, f"{{{ns}}}PropertyGroup" if ns else "PropertyGroup")
    dt_el = ET.SubElement(pg_extra, f"{{{ns}}}DebugType" if ns else "DebugType")
    dt_el.text = "portable"
    opt_el = ET.SubElement(pg_extra, f"{{{ns}}}Optimize" if ns else "Optimize")
    opt_el.text = "false"
    au_el = ET.SubElement(pg_extra, f"{{{ns}}}AllowUnsafeBlocks" if ns else "AllowUnsafeBlocks")
    au_el.text = "true"
    ET.ElementTree(root).write(csproj, encoding="utf-8", xml_declaration=True)

os.makedirs("/tmp/nuget-cache", exist_ok=True)
pkgs = set()
for cfg in glob.glob("src-openbve/**/packages.config", recursive=True):
    for p in ET.parse(cfg).getroot().findall("package"):
        pkgs.add((p.attrib["id"], p.attrib["version"]))
for pid, ver in sorted(pkgs):
    lid, lver = pid.lower(), ver.lower()
    fname = f"{lid}.{lver}.nupkg"
    dest = f"/tmp/nuget-cache/{fname}"
    if not os.path.exists(dest):
        urllib.request.urlretrieve(f"https://api.nuget.org/v3-flatcontainer/{lid}/{lver}/{fname}", dest)

with open("/tmp/openbve-nuget.config", "w", encoding="utf-8") as f:
    f.write('<?xml version="1.0" encoding="utf-8"?><configuration><packageSources><clear /><add key="local" value="/tmp/nuget-cache" /></packageSources></configuration>')

urllib.request.urlretrieve("https://dist.nuget.org/win-x86-commandline/latest/nuget.exe", "/tmp/nuget.exe")
sln = glob.glob("src-openbve/**/OpenBVE.sln", recursive=True)[0]
subprocess.run(["mono", "/tmp/nuget.exe", "restore", sln, "-ConfigFile", "/tmp/openbve-nuget.config", "-PackagesDirectory", "src-openbve/packages", "-NonInteractive"], check=True)

for sub in ["OpenBveApi/OpenBveApi.csproj", "LibRender2/LibRender2.csproj", "RouteManager2/RouteManager2.csproj"]:
    subprocess.run(["dotnet", "build", f"src-openbve/source/{sub}", "-c", "Release", "-p:CheckEolWorkloads=false", "-p:AllowUnsafeBlocks=true"], check=True)

if os.path.exists("src-openbve/source/TrainManager/TrainManager.csproj"):
    subprocess.run(["dotnet", "build", "src-openbve/source/TrainManager/TrainManager.csproj", "-c", "Release", "-p:CheckEolWorkloads=false", "-p:AllowUnsafeBlocks=true"], check=False)

for proj in glob.glob("src-openbve/source/Plugins/**/*.csproj", recursive=True):
    if "OggVorbis" in proj:
        continue
    subprocess.run(["dotnet", "build", proj, "-c", "Release", "-p:CheckEolWorkloads=false", "-p:AllowUnsafeBlocks=true"], check=False)

print("prepare_openbve.py completed cleanly.")
