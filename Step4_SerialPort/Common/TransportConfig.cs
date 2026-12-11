using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Transactions;

namespace Step4_SerialPort.Common
{
	public abstract class TransportConfig
	{
		public override string ToString()
		{
			PropertyInfo[] properties = GetType().GetProperties();
			if (properties.Length > 0)
			{
				StringBuilder builder = new StringBuilder();
				foreach (PropertyInfo property in properties)
				{
					Type type = property.PropertyType;
					if (!type.IsValueType && type != typeof(string)) continue;
					builder.AppendLine($"{property.Name} type is {property.PropertyType.FullName} valus is {property.GetValue(this)}");
				}
				return builder.ToString();
			}
			return string.Empty;
		}
	}
}
