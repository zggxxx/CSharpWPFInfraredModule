using Step4_SerialPort.Common.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Service.Impl
{
	public class ModbusRTUParser : IModbusParser
	{
		private readonly List<byte> _rxBuffer = new List<byte>();
		public List<byte[]> AppendFrames(byte[] receivedData)
		{
			if (receivedData == null || receivedData.Length <= 0) throw new ArgumentNullException(nameof(receivedData), "帧数据参数不能为空");
			List<byte[]> frames = new List<byte[]>();
			try
			{
				lock (_rxBuffer)
				{
					_rxBuffer.AddRange(receivedData);
					while (_rxBuffer.Count >= 2)
					{
						int validateFrameIndex = ValidateFrameIndex();
						if (validateFrameIndex == -1)
						{
							_rxBuffer.Clear();
							break;
						}
						if (validateFrameIndex > 0)
						{
							_rxBuffer.RemoveRange(0, validateFrameIndex);
						}
						byte code = _rxBuffer[1];
						int exceptedLength = 0;
						if ((code & 0x80) != 0)
						{
							exceptedLength = 5;
						}
						else if (code == 0x03)
						{
							if (_rxBuffer.Count < 3) break;
							int dataByteCount = _rxBuffer[2];
							if (dataByteCount > 250)
							{
								_rxBuffer.RemoveAt(0);
								continue;
							}
							exceptedLength = 3 + dataByteCount + 2;
						}
						else if (code == 0x06 || code == 0x10)
						{
							exceptedLength = 8;
						}
						if (_rxBuffer.Count >= exceptedLength)
						{
							byte[] frame = _rxBuffer.GetRange(0, exceptedLength).ToArray();
							if (ValidateCRC(frame))
							{
								_rxBuffer.RemoveRange(0, exceptedLength);
								frames.Add(frame);
							}
							else
							{
								_rxBuffer.RemoveAt(0);
								continue;
							}
						}
					}
					if (_rxBuffer.Count > 1024) _rxBuffer.Clear();
				}
			}
			catch (Exception)
			{
				_rxBuffer.Clear();
			}
			return frames;

		}
		private int ValidateFrameIndex()
		{
			for (int i = 0; i <= _rxBuffer.Count - 2; i++)
			{
				byte slaveId = _rxBuffer[i];
				byte funcCode = _rxBuffer[i + 1];
				bool isAddressValid = slaveId >= 0x01 && slaveId <= 0xF7;
				bool isFuncCodeValid = funcCode == 0x03 || funcCode == 0x06 || funcCode == 0x10 || (funcCode & 0x80) != 0;
				if (isAddressValid && isFuncCodeValid)
				{
					return i;
				}
			}
			return -1;
		}
		private bool ValidateCRC(byte[] frame) 
		{
			if(frame == null || frame.Length < 5) return false;
			int crc = CRC16.CRC(frame.Take(frame.Length - 2).ToArray());
			byte low = (byte)(crc & 0xFF);
			byte high = (byte)((crc >> 8) & 0xFF);
			return frame[frame.Length - 2] == low && frame[frame.Length - 1] == high;
		}
	}
}
