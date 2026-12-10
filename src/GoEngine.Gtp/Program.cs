using GoEngine.Core;
using GoEngine.Gtp;

new GtpHost(new GtpEngine(new GoGameFactory())).Run(Console.In, Console.Out);
return 0;
