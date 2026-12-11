using NLog;
using Step4_SerialPort.Common;
using Step4_SerialPort.Common.Utils;
using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Security.Cryptography.Pkcs;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Markup;

namespace Step4_SerialPort.Service.Impl
{
	public class ModbusRTUService : ICommunicationService
	{
		private static readonly ILogger Logger = LogManager.GetCurrentClassLogger();

		private readonly ITransport _transport;
		private readonly IModbusParser _modbusParser;
		private TransportConfig _currentConfig;

		private readonly object _stateLock = new object();
		private bool _isWaitingForReply = false;
		private string _currentCommandType = string.Empty;

		private CancellationTokenSource _reconnectCts;
		private CancellationTokenSource _timeoutCts;
		private int _reconnectCount = 0;
		private bool _isReconnecting = false;
		private readonly object _reconnectLock = new object();

		public IProgress<bool> OnConnectionStatusChanged { get; set; }
		public IProgress<Result> OnRawDataReceived {  get; set; }
		public IProgress<byte[]> OnFrameSent {  get; set; }

		public ModbusRTUService(ITransport transport,IModbusParser modbusParser)
		{
			_transport = transport;
			_modbusParser = modbusParser;

			_transport.OnDataReceived += Transport_OnDataReceived;
		}
		private void ResetState()
		{
			lock (_stateLock)
			{
				_isWaitingForReply = false;
				_currentCommandType = string.Empty;
			}
			var localTimeoutCts = Interlocked.Exchange(ref _timeoutCts,null);
			if (localTimeoutCts != null) 
			{
				try
				{
					localTimeoutCts.Cancel();
				}
				catch
				{
				}
			}

		}
		private void Transport_OnDataReceived(byte[] incomingData)
		{
			var frames = _modbusParser.AppendFrames(incomingData);
			foreach (var frame in frames) 
			{
				if (!ValidateCRC(frame)) continue;
				string commandType;
				lock (_stateLock)
				{
					if (!_isWaitingForReply)
					{
						Logger.Warn("收到不再等待的迟到数据，已丢弃");
						continue;
					}
					_isWaitingForReply = false;
					commandType = _currentCommandType;
					_currentCommandType = string.Empty;
				}
				var localTimeoutCts = Interlocked.Exchange(ref _timeoutCts,null);
				if (localTimeoutCts!=null)
				{
					try
					{
						localTimeoutCts.Cancel();
					}
					catch
					{
					}
				}
				string frameToStr = string.Join(' ',frame.Select(x => x.ToString("X2")));
				Result result = new Result();
				result.RawFrame = frame;
				result.CommandType = commandType;
				try
				{
					if ((frame[1] & 0x80) != 0)
					{
						byte exceptionCode = frame[2];
						result.Code = exceptionCode;
						result.Msg = $"硬件返回异常！功能码：{frame[1] & 0x7F}，异常码：{exceptionCode}";
					}
					else if (frame[1] == 0x03)
					{
						result.Code = frame[1];
						if (commandType == "BaudRates")
						{
							ushort value = (ushort)(frame[3] << 8 | frame[4]);
							string baudRate = value switch
							{
								0 => "9600",
								1 => "19200",
								2 => "38400",
								3 => "57600",
								4 => "115200",
								_ => "未知"
							};
							result.Msg = $"当前波特率{baudRate}";
							result.Data = baudRate;
						}
						else if (commandType == "Version")
						{
							byte mainVersion = frame[3];
							byte subVersion = frame[4];
							byte revision = frame[5];
							byte buildNumber = frame[6];
							result.Msg = $"版本号v{mainVersion}.{subVersion}.{revision}";
							result.Data = $"v{mainVersion}";
						}
						else if (commandType == "Addr")
						{
							ushort value = (ushort)(frame[3] << 8 | frame[4]);
							result.Msg = $"从站地址{value}";
							result.Data = value;
						}
						else if (commandType == "StudyStatus")
						{
							ushort value = (ushort)(frame[3] << 8 | frame[4]);
							result.Msg = $"学习状态{value}";
							result.Data = value;
						}
						else if (commandType == "QueryComboInterval")
						{
							ushort value = (ushort)(frame[3] << 8 | frame[4]);
							result.Msg = $"组合码间隔时间{value * 10}ms";
							result.Data = value;
						}
					}
					else if (frame[1] == 0x06 || frame[1] == 0x10)
					{
						result.Code = frame[1];
						if (commandType == "SetBaudRates")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							string baudRate = value switch
							{
								0 => "9600",
								1 => "19200",
								2 => "38400",
								3 => "57600",
								4 => "115200",
								_ => "未知"
							};
							result.Msg = $"波特率设置为{baudRate}";
						}
						else if (commandType == "SetAddr")
						{
							result.Msg = "地址设置为";
						}
						else if (commandType == "Study")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							result.Msg = $"设备{frame[0]}-{value + 1}组，开始学习内码";
						}
						else if (commandType == "SendRay")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							result.Msg = $"设备{frame[0]}-{value + 1}组，发射内码";
						}
						else if (commandType == "ExitStudy")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							result.Msg = $"设备{frame[0]}，停止学习";
						}
						else if (commandType == "Rest")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							result.Msg = $"设备{frame[0]}已重置";
						}
						else if (commandType == "Format")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							result.Msg = $"设备{frame[0]}格式化完成";
						}
						else if (commandType == "SetComboInterval")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							result.Msg = $"设备{frame[0]}组合码发送间隔设置为{value * 10}ms";
						}
						else if (commandType == "SendComboRay")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							result.Msg = $"设备{frame[0]}发送组合码";
						}
						else if (commandType == "TestPort")
						{
							ushort value = (ushort)(frame[4] << 8 | frame[5]);
							result.Msg = $"已发送测试指令，设备{frame[0]}红外发射器闪烁3下";
						}
					}
				}
				catch (Exception ex)
				{
					Logger.Error($"解析报文异常：{ex.Message}，报文：{frameToStr}");
					result.Msg = "报文解析失败，格式异常";
				}
				finally
				{
					Logger.Info($"接收报文：{frameToStr}");
				}
				OnRawDataReceived?.Report(result);
			}
		}
		private void TriggerReconnect()
		{
			CancellationToken localToken;
			CancellationTokenSource oldCts = null;
			lock (_reconnectLock)
			{
				if (_isReconnecting) return;
				_isReconnecting = true;

				oldCts = _reconnectCts;
				_reconnectCts = new CancellationTokenSource();
				localToken = _reconnectCts.Token;
			}
			if(oldCts != null)
			{
				try
				{
					oldCts.Cancel();
				}
				catch
				{
				}
				oldCts.Dispose();
			}
			OnConnectionStatusChanged?.Report(false);
			Task.Run(async () =>
			{
				try
				{
					while (!localToken.IsCancellationRequested)
					{
						try
						{
							_transport.Close();

							int currentCount = Volatile.Read(ref _reconnectCount);
							int waitSeconds = (int)Math.Pow(2, currentCount);
							if (waitSeconds > 30) waitSeconds = 30;
							Logger.Warn($"串口断开，尝试第 {currentCount + 1}，等待 {waitSeconds}秒...");
							await Task.Delay(waitSeconds * 1000, localToken);
							_transport.Open(_currentConfig);
							Interlocked.Exchange(ref _reconnectCount, 0);
							OnConnectionStatusChanged?.Report(true);
							Logger.Info("重连成功！");
							break;
						}
						catch (OperationCanceledException) { Logger.Info("重连已被用户取消"); break; }
						catch(Exception ex)
						{
							Interlocked.Increment(ref _reconnectCount);
							Logger.Error($"重连失败：{ex.Message}");
						}
					}
				}
				finally
				{
					lock (_reconnectLock)
					{
						_isReconnecting = false;
					}
					Logger.Info("重连任务已结束，状态机已复位。");
				}
			},localToken);
		}


		private byte[] BuildReadFrame(byte slaveId, ushort registerAddr, ushort count)
		{
			byte[] frame = new byte[8];
			frame[0] = slaveId;
			frame[1] = 0x03;
			frame[2] = (byte)(registerAddr >> 8);
			frame[3] = (byte)(registerAddr & 0xFF);
			frame[4] = (byte)(count >> 8);
			frame[5] = (byte)(count & 0xFF);
			int crc = CRC16.CRC(frame.Take(6).ToArray());
			frame[6] = (byte)(crc & 0xFF);
			frame[7] = (byte)((crc >> 8)&0xFF);
			return frame;
		}
		private byte[] BuildSingleWriteFrame(byte slaveId,ushort registerAddr,ushort value)
		{
			byte[] frame = new byte[8];
			frame[0] = slaveId;
			frame[1] = 0x06;
			frame[2] = (byte)(registerAddr >> 8);
			frame[3] = (byte)(registerAddr & 0xFF);
			frame[4] = (byte)(value >> 8);
			frame[5] = (byte)(value & 0xFF);
			int crc = CRC16.CRC(frame.Take(6).ToArray());
			frame[6] = (byte)(crc & 0xFF);
			frame[7] = (byte)((crc>>8) & 0xFF);
			return frame;
		}
		public byte[] BuildMultipleWriteFrame(byte slaveId, ushort registerAddr, ushort[] values)
		{
			int total = 9 + values.Length * 2;
			byte[] frame = new byte[total];
			frame[0] = slaveId;
			frame[1] = 0x10;
			frame[2] = (byte)(registerAddr >> 8);
			frame[3] = (byte)(registerAddr & 0xFF);
			frame[4] = (byte)(values.Length >> 8);
			frame[5] = (byte)(values.Length & 0xFF);
			frame[6] = (byte)(values.Length * 2);
			for (int i = 0; i < values.Length; i++)
			{
				frame[7 + i * 2] = (byte)(values[i] >> 8);
				frame[7 + i * 2 + 1] = (byte)(values[i] & 0xFF);
			}
			int crc = CRC16.CRC(frame.Take(total - 2).ToArray());
			frame[total - 2] = (byte)(crc & 0xFF);
			frame[total - 1] = (byte)(crc >> 8 & 0xFF);
			return frame;
		}
		private bool ValidateCRC(byte[] frame)
		{
			if (frame == null || frame.Length < 6) return false;
			int crc = CRC16.CRC(frame.Take(frame.Length - 2).ToArray());
			byte low = (byte)(crc & 0xFF);
			byte high = (byte)((crc >> 8) & 0xFF);
			return frame[frame.Length - 2] == low && frame[frame.Length - 1] == high;
		}
		public void Connect(TransportConfig config)
		{
			_transport.Open(config);
			_currentConfig = config;
			
			OnConnectionStatusChanged?.Report(true);
		}
		public void Disconnect()
		{
			var localTimeoutCts = Interlocked.Exchange(ref _timeoutCts, null);

			if (localTimeoutCts != null)
			{
				try
				{
					localTimeoutCts.Cancel();
				}
				catch
				{
				}
				localTimeoutCts.Dispose();
			}
			CancellationTokenSource oldCts = null;
			lock (_reconnectLock)
			{
				_isReconnecting = false;
				oldCts = _reconnectCts;
				_reconnectCts = null;
			}
			if (oldCts != null) 
			{
				try
				{
					oldCts.Cancel();
				}
				catch
				{
				}
				oldCts.Dispose();
			}

			Interlocked.Exchange(ref _reconnectCount,0);
			_transport.Close();
			OnConnectionStatusChanged?.Report(false);
		}
		public async Task SendRawBytes(byte[] frame) 
		{
			lock (_stateLock)
			{
				if (_isWaitingForReply)
				{
					throw new InvalidOperationException("上一条指令未响应，请稍后再试！");
				}
				_currentCommandType = "Normal";
				_isWaitingForReply = true;
			}
			try
			{
				var newCts = new CancellationTokenSource();
				var oldCts = Interlocked.Exchange(ref _timeoutCts, newCts);
				if(oldCts != null)
				{
					try
					{
						oldCts.Cancel();
					}
					catch 
					{
					}
					oldCts.Dispose();
				}
				_transport.Write(frame);
				OnFrameSent.Report(frame);
				await Task.Delay(1000,newCts.Token);

				throw new TimeoutException("等待设备响应超时");
			}
			catch (OperationCanceledException)
			{

			}
			catch (Exception ex) 
			{
				ResetState();
				TriggerReconnect();
				throw new Exception($"通信异常：{ex.Message}",ex);
			}
		}
		public async Task SendCommand(string currentCommandType, byte slaveId,object data)
		{
			lock (_stateLock)
			{
				if (_isWaitingForReply)
				{
					throw new InvalidOperationException("上一条指令未响应，请稍后再试！");
				}
				_isWaitingForReply = true;
				_currentCommandType = currentCommandType;
			}
			try
			{
				byte[] frame;
				switch (_currentCommandType)
				{
					case "TestPort":
						frame = BuildSingleWriteFrame(slaveId, 1, 0);
						break;
					case "BaudRates":
						frame = BuildReadFrame(slaveId, 2, 1);
						break;
					case "Version":
						frame = BuildReadFrame(slaveId, 6, 2);
						break;
					case "Addr":
						frame = BuildReadFrame(slaveId, 3, 1);
						break;
					case "SetAddr":
						frame = BuildSingleWriteFrame(slaveId, 3, (ushort)data);
						break;
					case "StudyStatus":
						frame = BuildReadFrame(slaveId, 19, 1);
						break;
					case "SetBaudRates":
						frame = BuildSingleWriteFrame(slaveId, 2, (ushort)data);
						break;
					case "Study":
						frame = BuildSingleWriteFrame(slaveId, 16, (ushort)data);
						break;
					case "ExitStudy":
						frame = BuildSingleWriteFrame(slaveId, 17, 0);
						break;
					case "SendRay":
						frame = BuildSingleWriteFrame(slaveId,18,(ushort)data);
						break;
					case "Reset":
						frame = BuildSingleWriteFrame(slaveId, 4, 0);
						break;
					case "Format":
						frame = BuildSingleWriteFrame(slaveId, 5, 0);
						break;
					case "QueryComboInterval":
						frame = BuildReadFrame(slaveId, 21, 1);
						break;
					case "SetComboInterval":
						frame = BuildSingleWriteFrame(slaveId, 21, (ushort)data);
						break;
					case "SendComboRay":
						frame = BuildMultipleWriteFrame(slaveId, 20, (ushort[])data);
						break;
					default:
						throw new ArgumentException($"位置的命令参数：{_currentCommandType}");
				}
				var newCts = new CancellationTokenSource();
				var oldCts = Interlocked.Exchange(ref _timeoutCts, newCts);
				if(oldCts != null)
				{
					try
					{
						oldCts.Cancel();
					}
					catch
					{
					}
					oldCts.Dispose();
				}
				OnFrameSent?.Report(frame);
				_transport.Write(frame);
				await Task.Delay(1000, newCts.Token);

				throw new TimeoutException("等待设备响应超时");
			}
			catch (OperationCanceledException)
			{

			}
			catch (Exception ex)
			{
				ResetState();
				TriggerReconnect();
				throw new Exception($"通信异常: {ex.Message}", ex);
			}
		}
	}
}
