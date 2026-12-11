using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Common
{
	public class ModbusTCPTransportConfig:TransportConfig
	{
		public string IPAddr { get; set; }
		public int Port { get; set; }
		/// <summary>
		/// 超时时间(ms)
		/// </summary>
		public int Timeout { get; set; }
	}
}
