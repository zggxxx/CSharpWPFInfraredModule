using Step4_SerialPort.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service
{
	public interface ITransport
	{
		public void Open(TransportConfig transportConfig);
		public void Close();
		public void Write(byte[] frame);
		public bool IsOpen();
		event Action<byte[]> OnDataReceived;
	}
}
