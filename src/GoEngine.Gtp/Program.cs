using GoEngine.Core;
using GoEngine.Gtp;

new GtpHost(new GtpEngine(new GoGameFactory(), playouts: GtpEngine.DefaultPlayouts)).Run(Console.In, Console.Out);
return 0;
