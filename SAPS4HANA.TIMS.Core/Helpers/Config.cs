using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

// SAPS4HANA.TIMS.Core/Helpers/Config.cs
using Microsoft.Extensions.Configuration;

namespace SAPS4HANA.TIMS.Core.Helpers
{
    public static class Config
    {
        private static IConfiguration _configuration;

        public static void Initialize(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public static string Get(string key)
        {
            return _configuration?[key];
        }

        public static T Get<T>(string key)
        {
            if (_configuration == null)
                return default;

            var value = _configuration.GetValue<T>(key);
            return value;
        }

        public static void Bind<T>(string section, T instance) where T : class
        {
            _configuration?.GetSection(section).Bind(instance);
        }
    }
}
