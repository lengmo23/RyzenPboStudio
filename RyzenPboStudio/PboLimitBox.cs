namespace RyzenPboStudio;

/// <summary>NumericUpDown always has a value. Keep its internal minimum out of Apply and BIOS writes until
/// a reading, a profile or an explicit edit supplies a target.</summary>
internal sealed class PboLimitBox : NumericUpDown
{
    private uint? _reading;
    private bool _hasValue;

    public uint? Target
    {
        get
        {
            if (UserEdit) ValidateEditText();
            return _hasValue && Value > 0 ? (uint)Value : null;
        }
    }

    public uint? Change => Target is { } v && v != _reading ? v : null;

    public void SetReading(decimal? value)
    {
        _reading = value is > 0 && value >= Minimum && value <= Maximum ? (uint)value.Value : null;
        _hasValue = _reading.HasValue;
        UserEdit = false;
        if (_reading is uint v) Value = v;
        UpdateEditText();
    }

    // While the write ran the user may have edited again, even back to the original value.
    public void Confirm(uint? submitted, decimal? actual)
    {
        if (submitted != null) _reading = (uint?)actual;
    }

    public void SetTarget(decimal value)
    {
        if (value < Minimum || value > Maximum) return;
        _hasValue = true;
        _reading = null;
        Value = value;
        UpdateEditText();
    }

    protected override void OnValueChanged(EventArgs e)
    {
        _hasValue = true;
        base.OnValueChanged(e);
    }

    protected override void ValidateEditText()
    {
        if (UserEdit && decimal.TryParse(Text, out var v) && v >= Minimum && v <= Maximum) _hasValue = true;
        base.ValidateEditText();
    }

    protected override void UpdateEditText()
    {
        if (_hasValue || UserEdit) base.UpdateEditText();
        else
        {
            ChangingText = true;
            Text = "";
        }
    }
}
