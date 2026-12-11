using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service
{
	public interface IModbusParser
	{
		List<byte[]> AppendFrames(byte[] frame);
	}
}
