using Step4_SerialPort.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service.Impl
{
	public class TcpTransport : ITransport
	{
		public event Action<byte[]> OnDataReceived;
		public void Close()
		{
			throw new NotImplementedException();
		}

		public bool IsOpen()
		{
			throw new NotImplementedException();
		}

		public void Open(TransportConfig transportConfig)
		{
			throw new NotImplementedException();
		}

		public void Write(byte[] frame)
		{
			throw new NotImplementedException();
		}
	}
}
