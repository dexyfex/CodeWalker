using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker.Core.GameFiles.Utils.TypeConverters
{
    public sealed class DictionaryPropertyDescripter<K, V> : PropertyDescriptor
    {
        private readonly KeyValuePair<K, V> node;

        public DictionaryPropertyDescripter(KeyValuePair<K, V> node)
            : base(node.Key.ToString(), null)
        {
            this.node = node;
        }

        private static string CSharpName(Type type)
        {
            var sb = new StringBuilder();
            var name = type.Name;
            if (!type.IsGenericType)
                return name;
            sb.Append(name.Substring(0, name.IndexOf('`')));
            sb.Append("<");
            sb.Append(string.Join(", ", type.GetGenericArguments()
                                            .Select(CSharpName)));
            sb.Append(">");
            return sb.ToString();
        }

        public override object GetValue(object component)
        {
            return node.Value;
        }

        public override bool IsReadOnly => true;

        public override string Name => node.Value.ToString();

        public override Type PropertyType => node.Value.GetType();

        public override Type ComponentType => typeof(Dictionary<K, V>);

        public override bool ShouldSerializeValue(object component) => false;

        public override bool CanResetValue(object component) => false;

        public override void ResetValue(object component)
        {

        }

        public override void SetValue(object component, object value)
        {

        }
    }

    internal sealed class DictionaryConverter<K, V> : CollectionConverter
    {
        public override bool GetPropertiesSupported(ITypeDescriptorContext context) => true;

        public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext context, object value, Attribute[] attributes)
        {
            if (value is not Dictionary<K, V> list || list.Count == 0)
                return base.GetProperties(context, value, attributes);

            var items = new PropertyDescriptorCollection(null);

            foreach (var item in list)
            {
                items.Add(new DictionaryPropertyDescripter<K, V>(item));
            }
            return items;
        }
    }
}
