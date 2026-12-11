using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Interop;

namespace Step4_SerialPort.Common
{
	public class Result
	{
		public byte Code { get; set; }
		public string CommandType {  get; set; }
		public byte[] RawFrame { get; set; }
		public object Data { get; set; }
		public string Msg { get; set; }
	}
}
