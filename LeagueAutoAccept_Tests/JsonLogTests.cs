using LeagueAutoAccept;
using NLog;
using NLog.Config;
using System;
using System.IO;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class JsonLogTests
    {
        private static LogFactory LoadShippedConfig(string from = null, string to = null)
        {
            string xml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "NLog.config"));
            if (from != null)
            {
                Assert.Contains(from, xml);
                xml = xml.Replace(from, to);
            }

            var factory = new LogFactory();
            factory.Configuration = XmlLoggingConfiguration.CreateFromXmlString(xml, factory);
            return factory;
        }

        [Fact]
        public void WhenTheShippedConfigIsLoaded_ThenJsonLogIsDiscardedAndTheNormalLogIsKept()
        {
            using var factory = LoadShippedConfig();

            var jsonLog = factory.GetLogger("JsonLog");
            Assert.False(jsonLog.IsTraceEnabled);
            Assert.False(jsonLog.IsDebugEnabled);
            Assert.False(jsonLog.IsErrorEnabled);
            Assert.True(factory.GetLogger("LeagueAutoAccept.LCU").IsDebugEnabled);
        }

        [Fact]
        public void WhenWriteToIsAddedToTheRule_ThenJsonLogIsOn()
        {
            const string rule = "<logger name=\"JsonLog\" minlevel=\"Trace\"";
            using var factory = LoadShippedConfig(rule, rule + " writeTo=\"logjson\"");

            Assert.True(factory.GetLogger("JsonLog").IsTraceEnabled);
        }

        [Fact]
        public void WhenFormattingABody_ThenObjectsTextAndEmptyValuesAreHandled()
        {
            Assert.Equal("{\"championId\":233}", LCU.FormatJson(new { championId = 233 }).Replace("\r", "").Replace("\n", "").Replace(" ", ""));
            Assert.Equal("[1]", LCU.FormatJson("[1]").Replace("\r", "").Replace("\n", "").Replace(" ", ""));
            Assert.Equal("not json", LCU.FormatJson("not json"));
            Assert.Equal("(empty)", LCU.FormatJson(""));
            Assert.Equal("(empty)", LCU.FormatJson(null));
        }
    }
}
