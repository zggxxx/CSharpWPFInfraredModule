using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Step4_SerialPort.Common
{
	public class ConfigService
	{
		private readonly string _configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"appconfig.json");
		public AppConfig Load()
		{
			try
			{
				if (!File.Exists(_configPath))
				{
					var defaultConfig = new AppConfig();
					defaultConfig.BuildTransportConfig();
					Save(defaultConfig);
					return defaultConfig;
				}
				string json = File.ReadAllText(_configPath);
				var config = JsonSerializer.Deserialize<AppConfig>(json)??new AppConfig();
				config.BuildTransportConfig();
				return config;
			}
			catch (Exception)
			{
				var fallback = new AppConfig();
				fallback.BuildTransportConfig();
				return fallback;
			}
		}
		public void Save(AppConfig config)
		{
			try
			{
				config.SyncToRawConfig();
				string json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
				File.WriteAllText(_configPath,json);
			}
			catch (Exception)
			{
			}
		}
	}
}
