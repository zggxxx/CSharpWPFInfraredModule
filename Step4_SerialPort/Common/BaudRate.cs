using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Common
{
	public class BaudRates
	{
		public string BaudRatesName {  get; set; }	
		public BaudRatesEnum Value { get; }
		public BaudRates(BaudRatesEnum baudRates = BaudRatesEnum.BR_9600)
		{
			BaudRatesName = Enum.GetName(typeof(BaudRatesEnum), baudRates).Substring(3);
			Value = baudRates;
		}
	}
	public enum BaudRatesEnum
	{
		BR_9600 = 9600,
		BR_19200 = 19200,
		BR_38400 = 38400,
		BR_57600 = 57600,
		BR_115200 = 115200,
	}
}
