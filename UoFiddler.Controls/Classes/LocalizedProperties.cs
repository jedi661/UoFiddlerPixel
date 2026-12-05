/***************************************************************************
 *
 * German / English in property grids.
 *   · [Category] / [DisplayName] / [Description] hold the German texts, [En("category", "name", "description")] the English ones.
 *   · LocalizedView.For(obj) wraps the object for PropertyGrid.SelectedObject: the grid shows the texts of the current
 *     UiLanguage, values are read and written on the object itself (type converters stay as they are).
 *   · LocalizedEnumConverter shows enum values in German (field name) or English ([En("…")] on the field).
 *
 * "THE BEER-WARE LICENSE"
 * As long as you retain this notice you can do whatever you want with
 * this stuff. If we meet some day, and you think this stuff is worth it,
 * you can buy me a beer in return.
 *
 ***************************************************************************/

using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace UoFiddler.Controls.Classes
{
    /// <summary>English texts of a property (category, name, description) or of an enum value (name)</summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public sealed class EnAttribute : Attribute
    {
        public EnAttribute(string name)
        {
            Name = name;
        }

        public EnAttribute(string category, string name, string description = null)
        {
            Category = category;
            Name = name;
            Description = description;
        }

        public string Category { get; }
        public string Name { get; }
        public string Description { get; }
    }

    /// <summary>Wraps an object for the property grid so that the texts follow UiLanguage</summary>
    public sealed class LocalizedView : ICustomTypeDescriptor
    {
        private readonly object _target;

        private LocalizedView(object target)
        {
            _target = target;
        }

        public object Target => _target;

        public static object For(object target) => target == null ? null : new LocalizedView(target);

        private sealed class Prop : PropertyDescriptor
        {
            private readonly PropertyDescriptor _inner;
            private readonly EnAttribute _en;

            public Prop(PropertyDescriptor inner) : base(inner)
            {
                _inner = inner;
                _en = inner.Attributes.OfType<EnAttribute>().FirstOrDefault();
            }

            public override string Category => !UiLanguage.German && !string.IsNullOrEmpty(_en?.Category) ? _en.Category : _inner.Category;
            public override string DisplayName => !UiLanguage.German && !string.IsNullOrEmpty(_en?.Name) ? _en.Name : _inner.DisplayName;
            public override string Description => !UiLanguage.German && _en != null ? _en.Description ?? string.Empty : _inner.Description;
            public override Type ComponentType => _inner.ComponentType;
            public override bool IsReadOnly => _inner.IsReadOnly;
            public override Type PropertyType => _inner.PropertyType;
            public override TypeConverter Converter => _inner.Converter;
            public override bool CanResetValue(object component) => _inner.CanResetValue(Unwrap(component));
            public override object GetValue(object component) => _inner.GetValue(Unwrap(component));
            public override void ResetValue(object component) => _inner.ResetValue(Unwrap(component));
            public override void SetValue(object component, object value) => _inner.SetValue(Unwrap(component), value);
            public override bool ShouldSerializeValue(object component) => _inner.ShouldSerializeValue(Unwrap(component));

            private static object Unwrap(object c) => c is LocalizedView v ? v._target : c;
        }

        public AttributeCollection GetAttributes() => TypeDescriptor.GetAttributes(_target, true);
        public string GetClassName() => TypeDescriptor.GetClassName(_target, true);
        public string GetComponentName() => TypeDescriptor.GetComponentName(_target, true);
        public TypeConverter GetConverter() => TypeDescriptor.GetConverter(_target, true);
        public EventDescriptor GetDefaultEvent() => TypeDescriptor.GetDefaultEvent(_target, true);
        public PropertyDescriptor GetDefaultProperty() => null;
        public object GetEditor(Type editorBaseType) => TypeDescriptor.GetEditor(_target, editorBaseType, true);
        public EventDescriptorCollection GetEvents() => TypeDescriptor.GetEvents(_target, true);
        public EventDescriptorCollection GetEvents(Attribute[] attributes) => TypeDescriptor.GetEvents(_target, attributes, true);
        public PropertyDescriptorCollection GetProperties() => GetProperties(null);

        public PropertyDescriptorCollection GetProperties(Attribute[] attributes)
        {
            PropertyDescriptorCollection inner = attributes == null ? TypeDescriptor.GetProperties(_target, true) : TypeDescriptor.GetProperties(_target, attributes, true);
            return new PropertyDescriptorCollection(inner.Cast<PropertyDescriptor>().Select(p => (PropertyDescriptor)new Prop(p)).ToArray());
        }

        public object GetPropertyOwner(PropertyDescriptor pd) => _target;
    }

    /// <summary>Enum values in German (field name) or English ([En] on the field)</summary>
    public sealed class LocalizedEnumConverter : EnumConverter
    {
        public LocalizedEnumConverter(Type type) : base(type)
        {
        }

        private string Text(object value)
        {
            string name = Enum.GetName(EnumType, value) ?? value?.ToString() ?? string.Empty;
            if (UiLanguage.German)
            {
                return name;
            }

            FieldInfo f = EnumType.GetField(name);
            return f?.GetCustomAttribute<EnAttribute>()?.Name ?? name;
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value != null && value.GetType() == EnumType)
            {
                return Text(value);
            }

            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (object v in Enum.GetValues(EnumType))
                {
                    FieldInfo f = EnumType.GetField(Enum.GetName(EnumType, v)!);
                    if (string.Equals(s, f?.Name, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(s, f?.GetCustomAttribute<EnAttribute>()?.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        return v;
                    }
                }
            }

            return base.ConvertFrom(context, culture, value);
        }
    }
}
