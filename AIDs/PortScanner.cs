using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace AIDs
{

    namespace PortScanner
    {
        class Program
        {
            // 配置项（可根据需求调整）
            private static readonly string TargetIp = "85.50.75.164"; // 目标IP（支持域名，如"www.baidu.com"）
            private static readonly int StartPort = 5000;             // 起始端口
            private static readonly int EndPort = 50000;             // 结束端口
            private static readonly int TimeoutMs = 1000;          // 连接超时（毫秒）
            private static readonly int MaxThreads = 50;           // 最大并发线程数
            private static readonly List<int> OpenPorts = new List<int>(); // 存储开放的端口
            private static readonly object LockObj = new object(); // 线程安全锁
            private static int ScannedCount = 0;                   // 已扫描端口数

            static async Task Main(string[] args)
            {
                Console.WriteLine("===== C# 端口扫描工具 =====");
                Console.WriteLine($"目标IP：{TargetIp}");
                Console.WriteLine($"扫描范围：{StartPort} - {EndPort}");
                Console.WriteLine($"超时时间：{TimeoutMs}ms | 最大并发：{MaxThreads}线程");
                Console.WriteLine("-------------------------\n");

                // 解析目标IP（处理域名转IP）
                IPAddress targetIpAddress;
                try
                {
                    targetIpAddress = IPAddress.Parse(TargetIp);
                }
                catch
                {
                    // 域名解析
                    var hostEntry = await Dns.GetHostEntryAsync(TargetIp);
                    targetIpAddress = hostEntry.AddressList[0]; // 取第一个IP
                }

                // 构建端口列表
                var portsToScan = new List<int>();
                for (int port = StartPort; port <= EndPort; port++)
                {
                    portsToScan.Add(port);
                }

                // 多线程扫描（限制并发数）
                var semaphore = new SemaphoreSlim(MaxThreads);
                var tasks = new List<Task>();

                foreach (var port in portsToScan)
                {
                    await semaphore.WaitAsync(); // 控制并发数
                    tasks.Add(Task.Run(async () =>
                    {
                        try
                        {
                            // 扫描TCP端口（核心逻辑）
                            bool isOpen = await ScanTcpPortAsync(targetIpAddress, port);
                            if (isOpen)
                            {
                                lock (LockObj)
                                {
                                    OpenPorts.Add(port);
                                    Console.ForegroundColor = ConsoleColor.Green;
                                    Console.WriteLine($"[+] 端口 {port} (TCP) 开放");
                                    Console.ResetColor();
                                }
                            }
                            // 可选：扫描UDP端口（注释掉则仅扫TCP）
                            // bool udpOpen = await ScanUdpPortAsync(targetIpAddress, port);
                            // if (udpOpen)
                            // {
                            //     lock (LockObj)
                            //     {
                            //         OpenPorts.Add(port);
                            //         Console.ForegroundColor = ConsoleColor.Blue;
                            //         Console.WriteLine($"[+] 端口 {port} (UDP) 开放");
                            //         Console.ResetColor();
                            //     }
                            // }
                        }
                        catch (Exception ex)
                        {
                            // 忽略单个端口的异常（如权限不足）
                            Console.WriteLine($"[!] 端口 {port} 扫描异常：{ex.Message}");
                        }
                        finally
                        {
                            // 更新进度
                            lock (LockObj)
                            {
                                ScannedCount++;
                                Console.Write($"\r扫描进度：{ScannedCount}/{portsToScan.Count} 端口");
                            }
                            semaphore.Release();
                        }
                    }));
                }

                // 等待所有扫描任务完成
                await Task.WhenAll(tasks);

                // 输出最终结果
                Console.WriteLine("\n\n-------------------------");
                Console.WriteLine("扫描完成！开放的端口列表：");
                if (OpenPorts.Count == 0)
                {
                    Console.WriteLine("无开放端口");
                }
                else
                {
                    OpenPorts.Sort();
                    Console.WriteLine(string.Join(", ", OpenPorts));
                }
            }

            /// <summary>
            /// 扫描TCP端口（核心方法）
            /// </summary>
            /// <param name="ip">目标IP</param>
            /// <param name="port">端口号</param>
            /// <returns>是否开放</returns>
            private static async Task<bool> ScanTcpPortAsync(IPAddress ip, int port)
            {
                using var tcpClient = new TcpClient();
                var connectTask = tcpClient.ConnectAsync(ip, port);
                var timeoutTask = Task.Delay(TimeoutMs);

                // 等待连接或超时
                var completedTask = await Task.WhenAny(connectTask, timeoutTask);
                if (completedTask == connectTask)
                {
                    tcpClient.Close();
                    return true; // 连接成功 → 端口开放
                }
                return false; // 超时 → 端口关闭/不可达
            }

            /// <summary>
            /// 扫描UDP端口（辅助方法，准确率低于TCP）
            /// </summary>
            /// <param name="ip">目标IP</param>
            /// <param name="port">端口号</param>
            /// <returns>是否开放</returns>
            private static async Task<bool> ScanUdpPortAsync(IPAddress ip, int port)
            {
                using var udpClient = new UdpClient();
                udpClient.Client.ReceiveTimeout = TimeoutMs;
                try
                {
                    // 发送空数据包
                    var emptyData = new byte[0];
                    await udpClient.SendAsync(emptyData, emptyData.Length, new IPEndPoint(ip, port));

                    // 尝试接收响应（无响应≠关闭，ICMP不可达=关闭）
                    var receiveTask = udpClient.ReceiveAsync();
                    var timeoutTask = Task.Delay(TimeoutMs);
                    var completedTask = await Task.WhenAny(receiveTask, timeoutTask);

                    if (completedTask == timeoutTask)
                    {
                        return true; // 无响应 → 可能开放（UDP无连接特性）
                    }
                    // 接收到数据 → 开放
                    return true;
                }
                catch (SocketException ex)
                {
                    // 10054 = 连接被拒绝 → 端口关闭
                    return ex.SocketErrorCode != SocketError.ConnectionReset;
                }
            }
        }
    }

}
