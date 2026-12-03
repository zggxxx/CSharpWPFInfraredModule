
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Step4_SerialPort.Common.Utils
{
	public static class CRC16
	{
		public static int CRC(byte[] data)
		{
			int crc = 0xFFFF;
			foreach(byte d in data)
			{
				crc ^= (d & 0xFF);
				for(int i = 0;i<8; i++)
				{
					if((crc & 0x0001) != 0)
					{
						crc = (crc >> 1) ^ 0xA001;
					}
					else
					{
						crc >>= 1;
					}
				}
			}
			return crc & 0xFFFF;
		}
	}
}
