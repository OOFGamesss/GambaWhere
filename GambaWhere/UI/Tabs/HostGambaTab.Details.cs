using Dalamud.Interface;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class HostGambaTab
{
    private const string AutoEndDialog = "autoEnd";
    private const int DescriptionBuffer = 512;
    private const int LongestDescription = 511;
    private const float DetailsStackWidth = 480f;

    private bool _openAutoEndDialog;

    private void DrawSessionDetailsCard()
    {
        using var card = UiCard.Begin("details", CardStyle.Panel, "Session Details");
        if (!card.Success)
            return;

        using (var columns = UiColumns.Begin("detailColumns", [2f, 1f], DetailsStackWidth))
        {
            DrawDescriptionField();
            columns.Next();
            DrawFact("Current Location", _playerInfo.GetCurrentLocation() ?? "Unknown");
            DrawAutoEndControl();
        }

        DrawAutoEndDialog();
    }

    private void DrawDescriptionField()
    {
        var description = _form.Description;
        if (UiTextField.DrawMultiline("description", "Description", ref description, DescriptionBuffer))
            _form.Description = description;

        var length = _form.Description.Length;
        var isOverLimit = length >= LongestDescription;
        var count = $"{length} / {LongestDescription}";
        var text = isOverLimit ? $"{count} - Description is too long!" : count;
        DrawCharacterCount(text, isOverLimit);
    }

    private void DrawAutoEndControl()
    {
        var autoEnd = _form.AutoEndEnabled;
        if (UiCheckbox.Draw("autoEnd", "Auto End Session", ref autoEnd))
        {
            _form.AutoEndEnabled = autoEnd;
            _openAutoEndDialog = autoEnd;
        }

        if (!_form.AutoEndEnabled)
            return;

        var duration = $"{_form.AutoEndHours}h {_form.AutoEndMinutes}m";
        if (UiButton.Draw("autoEndSummary", FontAwesomeIcon.Clock, duration, Variant.Secondary))
            _openAutoEndDialog = true;
    }

    private void DrawAutoEndDialog()
    {
        if (_openAutoEndDialog)
        {
            UiDialog.Open(AutoEndDialog);
            _openAutoEndDialog = false;
        }

        using var dialog = UiDialog.Begin(AutoEndDialog, "Auto End After", closeLabel: "Done");
        if (!dialog.Success)
            return;

        using var fields = UiColumns.Begin("autoEndFields", [1f, 1f], 0f);
        var hours = _form.AutoEndHours;
        if (UiNumberField.Draw("hours", "Hours", ref hours, 0, 23))
            _form.AutoEndHours = hours;

        fields.Next();
        var minutes = _form.AutoEndMinutes;
        if (UiNumberField.Draw("minutes", "Minutes", ref minutes, 0, 59))
            _form.AutoEndMinutes = minutes;
    }
}
