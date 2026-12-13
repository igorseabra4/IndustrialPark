using System;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace IndustrialPark.SaveFile;

[TypeConverter(typeof(SceneInstancesConverter))]
public class SceneInstances
{
    private readonly Section_Scene section;
    private readonly string gameFolder;
    private readonly SceneState state;
    private byte[] lastData;

    internal SceneInstances(Section_Scene section, string gameFolder)
    {
        this.section = section;
        this.gameFolder = SaveFileScene.ValidateGameFolder(gameFolder);
        state = SaveFileScene.Read(section, this.gameFolder);
        if (state.Error != null || (state.IsVisited && !state.CompleteContext))
            throw new InvalidDataException(state.Error ?? "Cannot edit an incomplete scene layout.");
        lastData = section.Data.ToArray();
        Properties = new PropertyDescriptorCollection(state.Assets.Select((asset, index) =>
        {
            var instance = new SceneInstance(this, asset);
            return (PropertyDescriptor)new SceneInstanceProperty("Asset" + index,
                $"{index + 1:D3}: {asset.Name} [0x{asset.AssetID:X8}]", typeof(SceneInstances), typeof(SceneInstance),
                $"{asset.AssetType}; source: {Path.GetFileName(asset.Source)}; first serial bit: {asset.BitOffset}.",
                () => instance, null);
        }).ToArray(), true);
    }

    internal PropertyDescriptorCollection Properties { get; }
    internal bool IsCurrent => ReferenceEquals(section.Instances, this) && section.SavePlatform == state.SavePlatform &&
        string.Equals(section.SceneID, state.SceneID, StringComparison.OrdinalIgnoreCase) && section.Data.SequenceEqual(lastData);

    private void SetValue(SceneField field, object value)
    {
        if (!IsCurrent)
            throw new InvalidOperationException("The scene data changed. Reselect the scene to reload its instances before editing.");
        long previous = field.IntegerValue;
        if (field.Type == SaveFileScene.DataType.Float)
        {
            if (value is not float)
                throw new ArgumentException("Enter a single-precision floating-point number.", nameof(value));
            field.Value = value;
        }
        else
        {
            if (value is not long integer)
                throw new ArgumentException("Enter an integer.", nameof(value));
            field.IntegerValue = integer;
        }
        byte[] updated;
        try
        {
            updated = SaveFileScene.Write(state, gameFolder);
        }
        catch
        {
            field.IntegerValue = previous;
            throw;
        }
        section.SetInstanceData(this, updated);
        lastData = updated.ToArray();
    }

    public override string ToString() => state.IsVisited ? $"{state.Assets.Count} persistent assets" : "Unvisited (no saved asset state)";

    [TypeConverter(typeof(SceneInstancesConverter))]
    internal sealed class SceneInstance
    {
        private readonly SceneAssetState asset;

        internal SceneInstance(SceneInstances owner, SceneAssetState asset)
        {
            this.asset = asset;
            Properties = new PropertyDescriptorCollection(asset.Fields.Select((field, index) =>
                (PropertyDescriptor)new SceneInstanceProperty("Field" + index, field.Name, typeof(SceneInstance),
                    field.Type == SaveFileScene.DataType.Float ? typeof(float) : typeof(long),
                    $"Serial bits {field.BitOffset}..{field.BitOffset + field.BitWidth - 1} ({field.BitWidth} bits, {field.Type}). " +
                    (field.Type == SaveFileScene.DataType.Float ? "Single-precision floating-point number." :
                        field.Type == SaveFileScene.DataType.S16 ? "Allowed: -32768..32767." : $"Allowed: 0..{(1L << field.BitWidth) - 1}."),
                    () => field.Type == SaveFileScene.DataType.Float ? field.Value : field.IntegerValue,
                    value => owner.SetValue(field, value))).ToArray(), true);
        }

        internal PropertyDescriptorCollection Properties { get; }
        public override string ToString() => asset.Fields.Count == 0 ? "No room bits" : $"{asset.AssetType} ({asset.Fields.Count} fields)";
    }
}

public sealed class SceneInstancesConverter : ExpandableObjectConverter
{
    public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext context, object value, Attribute[] attributes) => value switch
    {
        SceneInstances instances => instances.Properties,
        SceneInstances.SceneInstance instance => instance.Properties,
        _ => base.GetProperties(context, value, attributes)
    };
}

internal sealed class SceneInstanceProperty : PropertyDescriptor
{
    private readonly Type componentType;
    private readonly Type propertyType;
    private readonly Func<object> getValue;
    private readonly Action<object> setValue;

    internal SceneInstanceProperty(string name, string displayName, Type componentType, Type propertyType,
        string description, Func<object> getValue, Action<object> setValue)
        : base(name, new Attribute[] { new DisplayNameAttribute(displayName), new DescriptionAttribute(description) })
    {
        this.componentType = componentType;
        this.propertyType = propertyType;
        this.getValue = getValue;
        this.setValue = setValue;
    }

    public override Type ComponentType => componentType;
    public override Type PropertyType => propertyType;
    public override bool IsReadOnly => setValue == null;
    public override bool CanResetValue(object component) => false;
    public override object GetValue(object component) => getValue();
    public override void SetValue(object component, object value)
    {
        if (IsReadOnly)
            throw new InvalidOperationException("This property is read-only.");
        setValue(value);
        OnValueChanged(component, EventArgs.Empty);
    }
    public override void ResetValue(object component) => throw new NotSupportedException();
    public override bool ShouldSerializeValue(object component) => false;
}
