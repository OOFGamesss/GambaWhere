using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Services;
using GambaWhere.Utility;
using PluginUI.Components;

namespace GambaWhere.UI.Components;

public sealed class ProfileImageCropper
{
    private const string DialogId = "profileCropper";
    private const float ViewportSize = 300f;
    private const float CircleThickness = 2f;
    private const float OutsideDim = 0.65f;
    private const float WheelStep = 0.1f;
    private const float ZoomStep = 0.1f;
    private const int ZoomDecimals = 2;
    private const uint Untinted = uint.MaxValue;

    private string? _sourcePath;
    private float _zoom = ProfileCropGeometry.MinZoom;
    private float _centerX = 0.5f;
    private float _centerY = 0.5f;
    private bool _openRequested;

    public void Open(string sourcePath, float zoom, float centerX, float centerY)
    {
        _sourcePath = sourcePath;
        _zoom = Math.Clamp(zoom, ProfileCropGeometry.MinZoom, ProfileCropGeometry.MaxZoom);
        _centerX = centerX;
        _centerY = centerY;
        _openRequested = true;
    }

    public bool Draw(ImageService imageService, out CropSelection selection)
    {
        selection = default;

        if (_openRequested)
        {
            UiDialog.Open(DialogId);
            _openRequested = false;
        }

        using var dialog = UiDialog.Begin(DialogId, "Adjust Picture", "Drag to move, scroll to zoom.");
        if (!dialog.Success)
            return false;

        if (_sourcePath == null)
        {
            ImGui.CloseCurrentPopup();
            return false;
        }

        DrawViewport(imageService.GetFromPath(_sourcePath));
        UiNumberField.Draw("zoom", "Zoom", ref _zoom, ProfileCropGeometry.MinZoom, ProfileCropGeometry.MaxZoom, ZoomStep, ZoomDecimals);
        if (!dialog.Option("apply", "Apply"))
            return false;

        selection = new CropSelection(_sourcePath, _zoom, _centerX, _centerY);
        return true;
    }

    private void DrawViewport(IDalamudTextureWrap? picture)
    {
        var side = ViewportSize * ImGuiHelpers.GlobalScale;
        var spare = ImGui.GetContentRegionAvail().X - side;
        if (spare > 0f)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (spare * 0.5f));

        ImGui.InvisibleButton("##picture", new Vector2(side));
        var isHovered = ImGui.IsItemHovered();
        var isDragged = ImGui.IsItemActive();
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();

        ImGui.GetWindowDrawList().AddRectFilled(min, max, ImGui.GetColorU32(ImGuiCol.FrameBg));
        if (picture != null)
        {
            if (isHovered)
                ZoomWithWheel();

            var pictureSize = MeasurePicture(picture, side);
            if (isDragged)
                MoveWithMouse(pictureSize);

            PaintPicture(picture, pictureSize, min, max);
        }

        PaintCircle(min, max);
    }

    private void ZoomWithWheel()
    {
        var wheel = ImGui.GetIO().MouseWheel;
        if (wheel == 0f)
            return;

        var zoom = _zoom * (1f + (wheel * WheelStep));
        _zoom = Math.Clamp(zoom, ProfileCropGeometry.MinZoom, ProfileCropGeometry.MaxZoom);
    }

    private Vector2 MeasurePicture(IDalamudTextureWrap picture, float side)
    {
        var cropSide = Math.Min(picture.Width, picture.Height) / _zoom;
        var pixelsPerSource = side / cropSide;
        return new Vector2(picture.Width * pixelsPerSource, picture.Height * pixelsPerSource);
    }

    private void MoveWithMouse(Vector2 pictureSize)
    {
        if (pictureSize.X <= 0f || pictureSize.Y <= 0f)
            return;

        var delta = ImGui.GetIO().MouseDelta;
        _centerX -= delta.X / pictureSize.X;
        _centerY -= delta.Y / pictureSize.Y;
    }

    private void PaintPicture(IDalamudTextureWrap picture, Vector2 pictureSize, Vector2 min, Vector2 max)
    {
        var (uv0, uv1) = ProfileCropGeometry.SquareUv(picture.Width, picture.Height, _zoom, _centerX, _centerY);
        _centerX = (uv0.X + uv1.X) * 0.5f;
        _centerY = (uv0.Y + uv1.Y) * 0.5f;

        var middle = (min + max) * 0.5f;
        var pictureMin = middle - new Vector2(_centerX * pictureSize.X, _centerY * pictureSize.Y);
        var radius = (max.X - min.X) * 0.5f;
        var drawList = ImGui.GetWindowDrawList();

        using var clip = ImRaii.PushClipRect(min, max, true);
        drawList.AddImage(picture.Handle, pictureMin, pictureMin + pictureSize);
        drawList.AddRectFilled(min, max, ImGui.GetColorU32(ImGuiCol.FrameBg, OutsideDim));
        drawList.AddImageRounded(picture.Handle, min, max, uv0, uv1, Untinted, radius);
    }

    private static void PaintCircle(Vector2 min, Vector2 max)
    {
        var middle = (min + max) * 0.5f;
        var radius = (max.X - min.X) * 0.5f;
        var thickness = CircleThickness * ImGuiHelpers.GlobalScale;
        ImGui.GetWindowDrawList().AddCircle(middle, radius, ImGui.GetColorU32(ImGuiCol.CheckMark), 0, thickness);
    }

    public readonly record struct CropSelection(string SourcePath, float Zoom, float CenterX, float CenterY);
}
