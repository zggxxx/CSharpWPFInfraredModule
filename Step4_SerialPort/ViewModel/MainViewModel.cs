using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Step4_SerialPort.Common;
using Step4_SerialPort.Common.Utils;
using Step4_SerialPort.Service;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;

namespace Step4_SerialPort.ViewModel
{
	public partial class  MainViewModel: ObservableValidator
	{
		private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
		private readonly ISerialPortService serialPortService;

		private readonly IProgress<byte[]> HandleFrame;
		private string _currentCommandType = string.Empty;
		public ObservableCollection<string> SerialPorts { get; } = new();
		public ObservableCollection<BaudRates> BaudRates { get; } = new ();
		public ObservableCollection<int> StudyGroups { get; } = new ObservableCollection<int> (Enumerable.Range(1,84));
		public ObservableCollection<int> ComboStudyGroups { get; } = new();
		public ObservableCollection<int> Addrs { get; } = new ObservableCollection<int>(Enumerable.Range(1,247));

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(StartCommand))]
		public BaudRatesEnum _selectedBaudRates = BaudRatesEnum.BR_115200;

		[ObservableProperty]
		public int _selectedBaudRatesIndex = 0;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(StartCommand))]
		public string _selectedSerialPort;

		[ObservableProperty]
		public int _selectedStudyGroup = 1;

		[ObservableProperty]
		public int _selectedCbStudyGroup = 1;

		[ObservableProperty]
		public int _addedCbStudyGroup = -1;

		[ObservableProperty]
		public int _selectedAddr = 1;

		private int _addr = 1;

		[Required]
		[Range(0,2550)]
		[NotifyDataErrorInfo]
		[ObservableProperty]
		private int? _interval = 100;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(SendUserInputCommand))]
		public string _inputText;

		[ObservableProperty]
		public string _receivedText;

		private readonly StringBuilder _outPutTxt = new StringBuilder();

		[ObservableProperty]
		public string _msg;

		[ObservableProperty]
		public string _resultMsg;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(SendUserInputCommand)),NotifyCanExecuteChangedFor(nameof(StartCommand)),
		NotifyCanExecuteChangedFor(nameof(StopCommand)),NotifyCanExecuteChangedFor(nameof(TestPortCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryBaudRatesCommand)), NotifyCanExecuteChangedFor(nameof(SetBaudRatesCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryAddrCommand)),NotifyCanExecuteChangedFor(nameof(SetAddrCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryStudyStatusCommand)), NotifyCanExecuteChangedFor(nameof(StudyCommand)),
		NotifyCanExecuteChangedFor(nameof(SendRayCommand)), NotifyCanExecuteChangedFor(nameof(QueryVersionCommand)),
		NotifyCanExecuteChangedFor(nameof(ExitStudyCommand)),NotifyCanExecuteChangedFor(nameof(ResetCommand)),
		NotifyCanExecuteChangedFor(nameof(DeviceFormatCommand)),NotifyCanExecuteChangedFor(nameof(QueryComboIntervalCommand)),
		NotifyCanExecuteChangedFor(nameof(SetComboIntervalCommand))]
		public bool _isRunning = false;

		private readonly DispatcherTimer _timer;
		[ObservableProperty]
		[NotifyCanExecuteChangedFor(nameof(SendUserInputCommand)), NotifyCanExecuteChangedFor(nameof(StartCommand)),
		NotifyCanExecuteChangedFor(nameof(StopCommand)), NotifyCanExecuteChangedFor(nameof(TestPortCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryBaudRatesCommand)), NotifyCanExecuteChangedFor(nameof(SetBaudRatesCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryAddrCommand)), NotifyCanExecuteChangedFor(nameof(SetAddrCommand)),
		NotifyCanExecuteChangedFor(nameof(QueryStudyStatusCommand)), NotifyCanExecuteChangedFor(nameof(StudyCommand)),
		NotifyCanExecuteChangedFor(nameof(SendRayCommand)), NotifyCanExecuteChangedFor(nameof(QueryVersionCommand)),
		NotifyCanExecuteChangedFor(nameof(ExitStudyCommand)), NotifyCanExecuteChangedFor(nameof(ResetCommand)),
		NotifyCanExecuteChangedFor(nameof(DeviceFormatCommand)), NotifyCanExecuteChangedFor(nameof(QueryComboIntervalCommand)),
		NotifyCanExecuteChangedFor(nameof(SetComboIntervalCommand))]
		private bool _isWaitingForReply = false;

		[RelayCommand(CanExecute = nameof(CanStart))]
		public void Start()
		{
			if (!string.IsNullOrEmpty(SelectedSerialPort)) {
				if (!serialPortService.	IsOpen())
				{
					try
					{
						IsWaitingForReply = false;
						serialPortService.HandleFrame = HandleFrame;
						serialPortService.Start(SelectedSerialPort,
						SelectedBaudRates,
						8,
						StopBits.One,
						Parity.None,
						Handshake.None);
					}
					catch (Exception ex)
					{
						Msg = $"打开失败：{ex.Message}";
						Logger.Error(Msg);
					}

				}
			}
		}
		private bool CanStart()=>!IsRunning && SelectedBaudRates != 0 && !string.IsNullOrEmpty(SelectedSerialPort);


		[RelayCommand(CanExecute = nameof(CanStop))]
		public void Stop()
		{
			try
			{
				if (serialPortService.IsOpen())
				{
					serialPortService.Close();
					Msg = "串口已关闭！";
					Logger.Info(Msg);
				}
			}
			catch (Exception ex)
			{
				Logger.Error($"关闭串口时发生异常：{ex.Message}");
				Msg = "关闭异常，请检查硬件";
			}
			finally
			{
				IsRunning = false;
				IsWaitingForReply = false;
				ReceivedText = string.Empty;
				ResultMsg = string.Empty;
				_outPutTxt.Clear();
			}

		}

		private bool CanStop() => IsRunning;

		[RelayCommand(CanExecute = nameof(CanSend))]
		public void SendUserInput() {
			try
			{
				byte[] source = InputText.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => Convert.ToByte(x, 16)).ToArray();
				if (source.Length < 6)
				{
					Msg = "指令长度不足";
					return;
				}
				byte[] frame = new byte[source.Length + 2];
				Array.Copy(source, frame, source.Length);
				int crc = CRC16.CRC(source);
				frame[source.Length] = (byte)(crc & 0xff);
				frame[source.Length + 1] = (byte)((crc >> 8) & 0xff);
				if (serialPortService.IsOpen())
				{
					SendCommand(frame);
				}
			}
			catch (Exception)
			{
				Msg = "发送失败：请输入正确的 16 进制格式（例如：01 03 00 00 00 01）";
			}
			
		}
		private bool CanSend() { return IsRunning && !string.IsNullOrEmpty(InputText); }
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void TestPort()
		{
			_currentCommandType = "TestPort";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr,1,0);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryBaudRates()
		{
			_currentCommandType = "BaudRates";
			byte[] frame = serialPortService.BuildReadFrame((byte)_addr, 2, 1);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryVersion()
		{
			_currentCommandType = "Version";
			byte[] frame = serialPortService.BuildReadFrame((byte)_addr,6,2);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryAddr()
		{
			_currentCommandType = "Addr";
			byte[] frame = serialPortService.BuildReadFrame((byte)_addr,3,1);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void SetAddr()
		{
			_currentCommandType = "SetAddr";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr,3,(ushort)SelectedAddr);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryStudyStatus()
		{
			_currentCommandType = "StudyStatus";
			byte[] frame = serialPortService.BuildReadFrame((byte)_addr,19,1);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void SetBaudRates()
		{
			_currentCommandType = "SetBaudRates";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr,2,(ushort)SelectedBaudRatesIndex);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void Study()
		{
			_currentCommandType = "Study";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr,16,(ushort)(SelectedStudyGroup - 1));
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void SendRay()
		{
			_currentCommandType = "SendRay";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr,18,(ushort)(SelectedStudyGroup - 1));
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void ExitStudy()
		{
			_currentCommandType = "ExitStudy";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr, 17, 0);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void Reset()
		{
			_currentCommandType = "Reset";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr,4,0);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void DeviceFormat()
		{
			_currentCommandType = "Format";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr,5,0);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCommand))]
		public void QueryComboInterval()
		{
			_currentCommandType = "QueryComboInterval";
			byte[] frame = serialPortService.BuildReadFrame((byte)_addr,21,1);
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSetInterval))]
		public void SetComboInterval()
		{
			_currentCommandType = "SetComboInterval";
			byte[] frame = serialPortService.BuildSingleWriteFrame((byte)_addr,21,(ushort)((Interval??100) /10));
			SendCommand(frame);
		}
		[RelayCommand(CanExecute = nameof(CanSendCombo))]
		public void SendComboRay()
		{
			_currentCommandType = "SendComboRay";
			byte[] frame = serialPortService.BuildMultipleWriteFrame((byte)_addr,20,ComboStudyGroups.Select(x=>(ushort)(x-1)).ToArray());
			SendCommand(frame);
		}
		[RelayCommand]
		public void AddComboStudyGroup()
		{
			if (ComboStudyGroups.IndexOf(SelectedCbStudyGroup) < 0 && ComboStudyGroups.Count < 8)
			{
				ComboStudyGroups.Add(SelectedCbStudyGroup);
			}
		}
		[RelayCommand]
		public void RemoveComboStudyGroup()
		{
			ComboStudyGroups.Remove(AddedCbStudyGroup);
		}

		private bool CanSendCommand() => IsRunning && IsWaitingForReply == false;
		private bool CanSetInterval() {
			return IsRunning && !HasErrors && IsWaitingForReply == false;
		}
		private bool CanSendCombo()=>IsRunning && ComboStudyGroups.Count > 0 && IsWaitingForReply == false;
		private void SendCommand(byte[] frame)
		{
			if (IsWaitingForReply)
			{
				Logger.Warn("上一指令尚未响应，拦截发送！");
				return; // 兜底拦截
			}
			try
			{
				IsWaitingForReply = true;
				_timer.Stop();
				_timer.Start();
				serialPortService.Send(frame);
				SendDisplayText(frame,"TX");
				Msg = "已发送指令";
				Logger.Info($"执行命令{_currentCommandType}，指令：{string.Join(' ',frame.Select(x=>x.ToString("X2")))}");
			}
			catch (Exception ex)
			{
				_timer.Stop();
				IsWaitingForReply = false;
				Msg = ex.Message;
				Logger.Error(Msg);
				serialPortService.TriggerReconnect();
			}
		}

		[RelayCommand]
		public void Clear()
		{
			_outPutTxt.Clear();
			ReceivedText = _outPutTxt.ToString();

		}
		public MainViewModel(ISerialPortService serialPortService)
		{
			this.serialPortService = serialPortService;
			string[] brs = Enum.GetNames(typeof(BaudRatesEnum));
			foreach (var br in brs)
			{
				if (Enum.TryParse<BaudRatesEnum>(br, out var v))
				{
					BaudRates.Add(new BaudRates(v));
				}
			}
			GetPorts();
			if (SerialPorts.Count > 0)
			{
				SelectedSerialPort = SerialPorts[0];
			}
			ErrorsChanged += (s, e) =>
			{
				SetComboIntervalCommand.NotifyCanExecuteChanged();
			};
			ComboStudyGroups.CollectionChanged += ComboStudyGroups_CollectionChanged;
			serialPortService.OnConnectionChanged = new Progress<bool>((isConnected)=> 
			{
				if (isConnected)
				{
					IsRunning = true;
					Msg = "串口连接成功！"; // 不管是重连还是手动，都提示这个
					Logger.Info(Msg);
				}
				else
				{
					IsRunning = false;
					IsWaitingForReply = false;
					Msg = "连接断开，正在尝试重连...";
					Logger.Warn(Msg);
				}
			});
			HandleFrame = new Progress<byte[]>((data) =>
			{
				_timer.Stop();
				IsWaitingForReply = false;
				try
				{
					if (!serialPortService.ValidateResponse(data))
					{
						Msg = "CRC校验失败，数据损坏！";
						return;
					}
					if ((data[1] & 0x80) != 0)
					{
						byte exceptionCode = data[2];
						Msg = $"硬件返回异常！功能码：{data[1] & 0x7F}，异常码：{exceptionCode}";
						return;
					}
					if (data[1] == 0x03)
					{
						if(_currentCommandType == "BaudRates")
						{
							ushort value = (ushort)(data[3] << 8 | data[4]);
							string baudRate = value switch
							{
								0 => "9600",
								1 => "19200",
								2 => "38400",
								3 => "57600",
								4 => "115200",
								_ => "未知"
							};
							ResultMsg = $"当前波特率{baudRate}";
						}
						else if(_currentCommandType == "Version")
						{
							byte mainVersion = data[3];
							byte subVersion = data[4];
							byte revision = data[5];
							byte buildNumber = data[6];
							ResultMsg = $"版本号v{mainVersion}.{subVersion}.{revision}";
						}
						else if (_currentCommandType == "Addr")
						{
							ushort value = (ushort)(data[3] << 8 | data[4]);
							ResultMsg = $"从站地址{value}";
						}
						else if (_currentCommandType == "StudyStatus")
						{
							ushort value = (ushort)(data[3] << 8 | data[4]);
							ResultMsg = $"学习状态{value}";
						}
						else if (_currentCommandType == "QueryComboInterval")
						{
							ushort value = (ushort)(data[3] << 8 | data[4]);
							ResultMsg = $"组合码间隔时间{value * 10}ms";
						}
					}
					else if (data[1] == 0x06 || data[1] == 0x10)
					{
						if (_currentCommandType == "SetBaudRates")
						{
							ushort value = (ushort)(data[4] << 8 | data[5]);
							string baudRate = value switch
							{
								0 => "9600",
								1 => "19200",
								2 => "38400",
								3 => "57600",
								4 => "115200",
								_ => "未知"
							};
							ResultMsg = $"波特率设置为{baudRate}";
						}
						else if(_currentCommandType == "SetAddr")
						{
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if (value == _addr)
							{
								_addr = SelectedAddr;
								ResultMsg = $"地址设置为{SelectedAddr}";
							}
							else
							{
								ResultMsg = $"地址{SelectedAddr}设置失败";
							}
						}
						else if (_currentCommandType == "Study")
						{
							ushort addr = (ushort)(data[2] << 8 | data[3]);
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if(addr == 0x10 && value >= 0 && value <= 83)
							{
								ResultMsg = $"设备{data[0]}-{value + 1}组，开始学习";
							}
							else
							{
								ResultMsg = $"设备{data[0]}-{value + 1}组，学习失败";
							}
						}
						else if (_currentCommandType == "SendRay")
						{
							ushort addr = (ushort)(data[2] << 8 | data[3]);
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if(addr == 0x12 && value >= 0 && value <= 83)
							{
								ResultMsg = $"设备{data[0]}-{value + 1}组，发射内码";
							}
							else
							{
								ResultMsg = $"设备{data[0]}-{value + 1}组，内码发射失败";
							}
						}
						else if (_currentCommandType == "ExitStudy")
						{
							ushort addr = (ushort)(data[2] << 8 | data[3]);
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if (addr == 0x11 && value == 0)
							{
								ResultMsg = $"设备{data[0]}，停止学习";
							}
							else
							{
								ResultMsg = $"设备{data[0]}，停止学习失败";
							}
						}
						else if(_currentCommandType == "Rest")
						{
							ushort addr = (ushort)(data[2] << 8 | data[3]);
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if (addr == 0x04 && value == 0)
							{
								ResultMsg = "重置完成";
							}
							else
							{
								ResultMsg = "重置失败";
							}
						}
						else if (_currentCommandType == "Format")
						{
							ushort addr = (ushort)(data[2] << 8 | data[3]);
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if (addr == 0x05 && value == 0)
							{
								ResultMsg = "格式化完成";
							}
							else
							{
								ResultMsg = "格式化失败";
							}
						}
						else if (_currentCommandType == "SetComboInterval")
						{
							ushort addr = (ushort)(data[2] << 8 | data[3]);
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if (addr == 0x15)
							{
								ResultMsg = $"组合码时间间隔设置为{value*10}ms";
							}
							else
							{
								ResultMsg = "组合码时间间隔设置失败";
							}
						}
						else if (_currentCommandType == "SendComboRay")
						{
							ushort addr = (ushort)(data[2] << 8 | data[3]);
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if(addr == 0x14)
							{
								ResultMsg = $"已发送{value}组合码";
							}
							else
							{
								ResultMsg = "组合码发送失败";
							}
						}
						else if (_currentCommandType == "TestPort")
						{
							ushort addr = (ushort)(data[2]<<8 | data[3]);
							ushort value = (ushort)(data[4] << 8 | data[5]);
							if(addr == 0x01 && value == 0x00)
							{
								ResultMsg = $"已发送测试指令，红外发射器闪烁3下";
							}
							else
							{
								ResultMsg = "测试指令发送失败";
							}
						}
					}
				}
				catch (Exception ex)
				{
					Logger.Error($"解析报文异常：{ex.Message}，报文：{string.Join(' ',data.Select(x => x.ToString("X2")))}");
					Msg = "报文解析失败，格式异常";
				}
				finally
				{
					_currentCommandType = string.Empty;
					Logger.Info($"接收报文：{string.Join(' ',data.Select(x=>x.ToString("X2")))}");
					SendDisplayText(data,"RX");
				}
			});
			_timer = new DispatcherTimer();
			_timer.Interval = TimeSpan.FromMilliseconds(1000);
			_timer.Tick += (s,e)=> 
			{
				_timer.Stop();
				if (IsWaitingForReply)
				{
					IsWaitingForReply = false;
					IsRunning = false;
					_currentCommandType = string.Empty;
					Msg = "通信超时！未收到设备回复，触发重连...";
					Logger.Error(Msg);
					try
					{
						serialPortService.DiscardOutBuffer();
						serialPortService.DiscardInBuffer();
					}
					catch
					{
					}
					serialPortService.ClearRxBuffer();
					serialPortService.TriggerReconnect();
				}
			};
		}


		private void ComboStudyGroups_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
		{
			SendComboRayCommand.NotifyCanExecuteChanged();
		}

		private void GetPorts()
		{
			SerialPorts.Clear();
			string[] ports = SerialPort.GetPortNames();
			foreach (var port in ports)
			{
				SerialPorts.Add(port);
			}
		}
		private void SendDisplayText(byte[] frame,string direction)
		{
			_outPutTxt.AppendLine($"{direction}:{string.Join(' ', frame.Select(x => x.ToString("X2")))}");
			ReceivedText = _outPutTxt.ToString();
		}

	}
}
