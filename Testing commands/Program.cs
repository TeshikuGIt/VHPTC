using MySql.Data.MySqlClient;
using MySqlX.XDevAPI.Common;
using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

class Program
{

    static List<int> wavelengths = new List<int>();

    static void Main()
    {
        for (int i = 0; i < 3694; i++)
        {
            wavelengths.Add(380 + i);
        }

        SerialPort port = new SerialPort("COM5", 115200, Parity.None, 8, StopBits.One);
        port.Handshake = Handshake.None;

        port.Open();
        Console.WriteLine("Port opened");

        SendCommand(port, "Command 1 : Online", new byte[] { 0x25, 0x00 });
        SendCommand(port, "Command 4 : Sampling State", new byte[] { 0x25, 0x03 });
        SendCommand(port, "Command 11 : Start Single Test", new byte[] { 0x25, 0x0E, 0x01 });

        port.DiscardInBuffer();
        Thread.Sleep(3000);

        SendCommand(port, "Command 13 : Read Test Result", new byte[] { 0x25, 0x13 });

        Thread.Sleep(1000);

        SendCommand(port, "Command 05 : Read Sample Data", new byte[] { 0x25, 0x04 });

        port.Close();
    }

    static void SendCommand(SerialPort port, string name, byte[] command)
    {
        Console.WriteLine("\n--------------------------------");
        Console.WriteLine(name);
        Console.WriteLine("Sending: " + BitConverter.ToString(command));

        port.Write(command, 0, command.Length);

        Thread.Sleep(800);

        List<byte> received = new List<byte>();

        while (port.BytesToRead > 0)
        {
            byte[] chunk = new byte[port.BytesToRead];
            port.Read(chunk, 0, chunk.Length);
            received.AddRange(chunk);
        }

        if (received.Count == 0)
        {
            Console.WriteLine("Reply: No response");
            return;
        }

        byte[] raw = received.ToArray();

        Console.WriteLine("HEX:");
        Console.WriteLine(BitConverter.ToString(raw));

        Console.WriteLine("\nASCII:");
        Console.WriteLine(BytesToAscii(raw));

        // ===== SAMPLE DATA GRAPH =====
        if (name.Contains("Read Sample Data") && raw.Length > 4)
        {
            byte[] data = new byte[raw.Length - 4];
            Array.Copy(raw, 4, data, 0, data.Length);

            int pointCount = data.Length / 2;
            ushort[] spectrum = new ushort[pointCount];

            // ---- Convert bytes to ushort ----
            for (int i = 0; i < pointCount; i++)
            {
                spectrum[i] = (ushort)((data[i * 2 + 1] << 8) | data[i * 2]);
            }

            Console.WriteLine("\nSample Data Points: " + pointCount);

            // ---- Find max value for scaling ----
            ushort max = spectrum.Max();

            Console.WriteLine("\n--- Spectrum Graph ---");

            int maxBarWidth = 50;

            for (int i = 0; i < spectrum.Length; i += 20)
            {
                int intensity = spectrum[i];

                int barLength = (int)((intensity / (double)max) * maxBarWidth);
                string bar = new string('#', barLength);

                // If you already have wavelengths list
                string label = (i < wavelengths.Count)
                    ? $"{wavelengths[i]}nm"
                    : $"Pt {i}";

                // Optional color
                if (i < wavelengths.Count)
                {
                    if (wavelengths[i] < 450)
                        Console.ForegroundColor = ConsoleColor.Blue;
                    else if (wavelengths[i] < 550)
                        Console.ForegroundColor = ConsoleColor.Green;
                    else
                        Console.ForegroundColor = ConsoleColor.Red;
                }

                Console.WriteLine($"{label.PadRight(8)} | {bar}");
                Console.ResetColor();
            }

            // ---- Peak detection ----
            int maxIndex = Array.IndexOf(spectrum, max);

            if (maxIndex < wavelengths.Count)
            {
                Console.WriteLine($"\nPeak at: {wavelengths[maxIndex]} nm (Value: {max})");
            }

        }

        static string BytesToAscii(byte[] data)
        {
            char[] chars = new char[data.Length];

            for (int i = 0; i < data.Length; i++)
            {
                if (data[i] >= 32 && data[i] <= 126)
                    chars[i] = (char)data[i];   // printable ASCII
                else
                    chars[i] = '.';             // non printable
            }

            return new string(chars);
        }

        if (name.Contains("Read Test Result") && raw.Length > 2)
        {
            byte[] data = new byte[raw.Length - 4];
            Array.Copy(raw, 4, data, 0, data.Length);

            SpecDataInfo result = BytesToStruct<SpecDataInfo>(data);

            bool isGood = result.Ra >= 80 && result.Elx >= 500;
            string status = isGood ? "Passed" : "Failed";
            Console.WriteLine("Test Result: " + status);

            Console.WriteLine("\nDecoded Measurement:");
            Console.WriteLine("Lux: " + result.Elx);
            Console.WriteLine("Foot Candle: " + result.Efc);
            Console.WriteLine("CCT: " + result.cct);
            Console.WriteLine("Duv: " + result.duv);
            Console.WriteLine("CRI (Ra): " + result.Ra);
            Console.WriteLine("X: " + result.x);
            Console.WriteLine("Y: " + result.y);
            Console.WriteLine("U: " + result.u);
            Console.WriteLine("V: " + result.v);
            Console.WriteLine("U2: " + result.u2);
            Console.WriteLine("V2: " + result.v2);
            Console.WriteLine("SDCM: " + result.sdcm);
            Console.WriteLine("CRI (Ra): " + result.Ra);
            for (int i = 0; i < 12; i++)
            {
                Console.WriteLine("CRI (R" + (i + 1) + "): " + result.Ri[i]);
            }
            Console.WriteLine("Irradiance (W/m²): " + result.Ee);
            Console.WriteLine("fSP: " + result.SP);
            Console.WriteLine("DominantWave: " + result.DominantWave);
            Console.WriteLine("Color Purity: " + result.Purity);
            Console.WriteLine("HlafWidth: " + result.HlafWidth);
            Console.WriteLine("PeakWave: " + result.Peak);
            Console.WriteLine("CentreWave: " + result.CentreWave);
            Console.WriteLine("CentroidWave: " + result.CentroidWave);
            Console.WriteLine("Rratio: " + result.Rratio);
            Console.WriteLine("Gratio: " + result.Gratio);
            Console.WriteLine("Bratio: " + result.Bratio);
            Console.WriteLine("CIE1931X: " + result.cie1931x);
            Console.WriteLine("CIE1931Y: " + result.cie1931y);
            Console.WriteLine("CIE1931Z: " + result.cie1931z);
            Console.WriteLine("PeakSignal: " + result.PeakSignal);
            Console.WriteLine("DarkSignal: " + result.DarkSignal);
            Console.WriteLine("CompensateLevel: " + result.CompensateLevel);

            string type = System.Text.Encoding.ASCII.GetString(result.iType).Trim('\0');
            string mark = System.Text.Encoding.ASCII.GetString(result.Mark).Trim('\0');

            Console.WriteLine("Device Type: " + type);
            Console.WriteLine("Description: " + mark);
            Console.WriteLine("Version: " + result.iVer);
            SaveToDatabase(result, status);
        }

    }

    static T BytesToStruct<T>(byte[] data) where T : struct
    {
        GCHandle handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        T result = Marshal.PtrToStructure<T>(handle.AddrOfPinnedObject());
        handle.Free();
        return result;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct SpecDataInfo
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 10)]
        public byte[] iType;

        public UInt16 iVer;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 24)]
        public byte[] Mark;

        public float Elx;
        public float Efc;
        public float cct;
        public float duv;

        public float x;
        public float y;

        public float u;
        public float v;

        public float u2;
        public float v2;

        public float sdcm;
        public float Ra;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15)]
        public float[] Ri;

        public float Ee;
        public float SP;
        public float DominantWave;
        public float Purity;
        public float HlafWidth;
        public float Peak;
        public float CentreWave;
        public float CentroidWave;

        public float Rratio;
        public float Gratio;
        public float Bratio;

        public float cie1931x;
        public float cie1931y;
        public float cie1931z;
        public float PeakSignal;
        public float DarkSignal;
        public float CompensateLevel;
    }

    static void SaveToDatabase(SpecDataInfo result, string status)
    {
        string connStr = "server=localhost;user=root;password=VHPTDB123;database=alldata;";

        using (MySqlConnection conn = new MySqlConnection(connStr))
        {
            conn.Open();

            string query = @"INSERT INTO reading_list 
        (Elx, Efc, cct, duv, x, y, u, v, u2, v2, sdcm, Ee, SP, ra, dominantwave, purity, peak, status, device_type, description, version)
        VALUES 
        (@Elx, @Efc, @cct, @duv, @x, @y, @u, @v, @u2, @v2, @sdcm, @Ee, @SP, @ra, @dw, @purity, @peak, @status, @type, @desc, @ver)";

            using (MySqlCommand cmd = new MySqlCommand(query, conn))
            {
                cmd.Parameters.AddWithValue("@Elx", result.Elx);
                cmd.Parameters.AddWithValue("@Efc", result.Efc);
                cmd.Parameters.AddWithValue("@cct", result.cct);
                cmd.Parameters.AddWithValue("@duv", result.duv);

                cmd.Parameters.AddWithValue("@x", result.x); 
                cmd.Parameters.AddWithValue("@y", result.y);
                cmd.Parameters.AddWithValue("@u", result.u);
                cmd.Parameters.AddWithValue("@v", result.v);

                cmd.Parameters.AddWithValue("@u2", result.u2);
                cmd.Parameters.AddWithValue("@v2", result.v2);

                cmd.Parameters.AddWithValue("@ra", result.Ra);
                cmd.Parameters.AddWithValue("@sdcm", result.sdcm);

                cmd.Parameters.AddWithValue("@Ee", result.Ee);
                cmd.Parameters.AddWithValue("@SP", result.SP);

                cmd.Parameters.AddWithValue("@dw", result.DominantWave);
                cmd.Parameters.AddWithValue("@purity", result.Purity);
                cmd.Parameters.AddWithValue("@peak", result.Peak);
                cmd.Parameters.AddWithValue("@status", status);

                string type = System.Text.Encoding.ASCII.GetString(result.iType).Trim('\0');
                string mark = System.Text.Encoding.ASCII.GetString(result.Mark).Trim('\0');

                cmd.Parameters.AddWithValue("@type", type);
                cmd.Parameters.AddWithValue("@desc", mark);
                cmd.Parameters.AddWithValue("@ver", result.iVer);

                cmd.ExecuteNonQuery();
            }
        }

        Console.WriteLine("✅ Data saved to database!");
    }

}