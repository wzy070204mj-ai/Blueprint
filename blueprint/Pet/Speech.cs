using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BlueprintPet {
 sealed class PetRecorder : IDisposable {
  [StructLayout(LayoutKind.Sequential)]
  struct WaveFormatEx {
   public ushort FormatTag, Channels;
   public uint SamplesPerSec, AvgBytesPerSec;
   public ushort BlockAlign, BitsPerSample, Size;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct WaveHdr {
   public IntPtr Data;
   public uint BufferLength, BytesRecorded;
   public IntPtr User;
   public uint Flags, Loops;
   public IntPtr Next, Reserved;
  }
  delegate void WaveInProc(IntPtr hwi, uint msg, IntPtr instance, IntPtr param1, IntPtr param2);

  [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr hwi, int deviceId, ref WaveFormatEx fmt, WaveInProc cb, IntPtr inst, uint flags);
  [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr hwi, IntPtr hdr, int size);
  [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr hwi, IntPtr hdr, int size);
  [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr hwi, IntPtr hdr, int size);
  [DllImport("winmm.dll")] static extern int waveInStart(IntPtr hwi);
  [DllImport("winmm.dll")] static extern int waveInStop(IntPtr hwi);
  [DllImport("winmm.dll")] static extern int waveInReset(IntPtr hwi);
  [DllImport("winmm.dll")] static extern int waveInClose(IntPtr hwi);

  const uint CALLBACK_FUNCTION = 0x00030000;
  const uint WIM_DATA = 0x3C0;
  const int SampleRate = 16000;
  const int ChunkBytes = 1920; // 60ms
  const int BufferCount = 6;

  IntPtr hWave;
  readonly WaveInProc callback;
  readonly IntPtr[] hdrPtrs = new IntPtr[BufferCount];
  readonly byte[][] rawBufs = new byte[BufferCount][];
  readonly GCHandle[] rawHandles = new GCHandle[BufferCount];
  readonly MemoryStream pcm = new MemoryStream();
  readonly object gate = new object();
  volatile bool stopping;
  public volatile int Level;

  public PetRecorder() {
   callback = OnData;
   var fmt = new WaveFormatEx {
    FormatTag = 1, Channels = 1, SamplesPerSec = SampleRate, BitsPerSample = 16, BlockAlign = 2, AvgBytesPerSec = SampleRate * 2, Size = 0
   };
   int res = waveInOpen(out hWave, -1, ref fmt, callback, IntPtr.Zero, CALLBACK_FUNCTION);
   if (res != 0) throw new InvalidOperationException("无法打开麦克风 (错误码 " + res + ")");
   int hdrSize = Marshal.SizeOf(typeof(WaveHdr));
   for (int i = 0; i < BufferCount; i++) {
    rawBufs[i] = new byte[ChunkBytes];
    rawHandles[i] = GCHandle.Alloc(rawBufs[i], GCHandleType.Pinned);
    var hdr = new WaveHdr { Data = rawHandles[i].AddrOfPinnedObject(), BufferLength = (uint)ChunkBytes };
    hdrPtrs[i] = Marshal.AllocHGlobal(hdrSize);
    Marshal.StructureToPtr(hdr, hdrPtrs[i], false);
    waveInPrepareHeader(hWave, hdrPtrs[i], hdrSize);
    waveInAddBuffer(hWave, hdrPtrs[i], hdrSize);
   }
   waveInStart(hWave);
  }

  void OnData(IntPtr hwi, uint msg, IntPtr inst, IntPtr p1, IntPtr p2) {
   if (msg != WIM_DATA || p1 == IntPtr.Zero) return;
   var hdr = (WaveHdr)Marshal.PtrToStructure(p1, typeof(WaveHdr));
   int recorded = (int)hdr.BytesRecorded;
   if (recorded > 0) {
    var buf = new byte[recorded];
    Marshal.Copy(hdr.Data, buf, 0, recorded);
    double sum = 0; int samples = recorded / 2;
    for (int i = 0; i + 1 < recorded; i += 2) { double v = BitConverter.ToInt16(buf, i); sum += v * v; }
    int rms = (int)Math.Sqrt(sum / Math.Max(1, samples));
    Level = Math.Min(100, (int)(rms / 50.0));
    lock (gate) pcm.Write(buf, 0, recorded);
   }
   if (!stopping && hWave != IntPtr.Zero) {
    try { waveInAddBuffer(hWave, p1, Marshal.SizeOf(typeof(WaveHdr))); } catch { }
   }
  }

  public string StopAndSaveWav() {
   stopping = true;
   if (hWave != IntPtr.Zero) {
    try { waveInStop(hWave); waveInReset(hWave); } catch { }
   }
   Thread.Sleep(40);
   byte[] raw;
   lock (gate) raw = pcm.ToArray();
   if (raw.Length < 4800) return null; // < 0.15s
   string path = Path.Combine(Path.GetTempPath(), "bluepet-asr-" + Guid.NewGuid().ToString("N") + ".wav");
   using (var fs = File.Create(path))
   using (var bw = new BinaryWriter(fs)) {
    bw.Write(Encoding.ASCII.GetBytes("RIFF"));
    bw.Write(36 + raw.Length);
    bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
    bw.Write(16);
    bw.Write((short)1);
    bw.Write((short)1);
    bw.Write(SampleRate);
    bw.Write(SampleRate * 2);
    bw.Write((short)2);
    bw.Write((short)16);
    bw.Write(Encoding.ASCII.GetBytes("data"));
    bw.Write(raw.Length);
    bw.Write(raw);
   }
   return path;
  }

  public void Dispose() {
   stopping = true;
   if (hWave != IntPtr.Zero) {
    try { waveInStop(hWave); waveInReset(hWave); } catch { }
    int hdrSize = Marshal.SizeOf(typeof(WaveHdr));
    for (int i = 0; i < BufferCount; i++) {
     if (hdrPtrs[i] != IntPtr.Zero) {
      try { waveInUnprepareHeader(hWave, hdrPtrs[i], hdrSize); } catch { }
      Marshal.FreeHGlobal(hdrPtrs[i]); hdrPtrs[i] = IntPtr.Zero;
     }
     if (rawHandles[i].IsAllocated) rawHandles[i].Free();
    }
    try { waveInClose(hWave); } catch { }
    hWave = IntPtr.Zero;
   }
   pcm.Dispose();
  }
 }

 sealed class SenseVoiceEngine : IDisposable {
  static readonly string SpeechRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Speech");
  static readonly string WorkerPath = Path.Combine(SpeechRoot, "asr_worker.py");
  static readonly string ModelPath = Path.Combine(SpeechRoot, "sense-voice", "model.int8.onnx");
  readonly object gate = new object();
  Process proc;
  bool ready;

  public static bool Available {
   get { return File.Exists(WorkerPath) && File.Exists(ModelPath); }
  }

  public void EnsureStarted(CancellationToken cancel) {
   lock (gate) {
    if (proc != null && !proc.HasExited && ready) return;
    StopLocked();
    if (!Available) throw new InvalidOperationException("未检测到本地 SenseVoice 中文语音模型。");
    string runtime = Path.Combine(SpeechRoot, "runtime311", "python.exe");
    bool bundled = File.Exists(runtime);
    var psi = new ProcessStartInfo(bundled ? runtime : "py", (bundled ? "-I -B " : "-3.11 ") + "\"" + WorkerPath + "\"") {
     UseShellExecute = false,
     CreateNoWindow = true,
     RedirectStandardInput = true,
     RedirectStandardOutput = true,
     RedirectStandardError = true,
     StandardOutputEncoding = Encoding.UTF8,
     StandardErrorEncoding = Encoding.UTF8,
     WorkingDirectory = SpeechRoot
    };
    psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
    psi.EnvironmentVariables["PYTHONUTF8"] = "1";
    proc = Process.Start(psi);
    if (proc == null) throw new InvalidOperationException("无法启动中文语音识别服务。");
    string line = proc.StandardOutput.ReadLine();
    if (cancel.IsCancellationRequested) { StopLocked(); return; }
    if (line != "READY") {
     string err = "";
     try { err = proc.StandardError.ReadToEnd(); } catch { }
     StopLocked();
     throw new InvalidOperationException("语音模型加载失败：" + (string.IsNullOrWhiteSpace(err) ? (line ?? "无响应") : err.Trim()));
    }
    ready = true;
   }
  }

  public string Transcribe(string wavPath, CancellationToken cancel) {
   EnsureStarted(cancel);
   if (cancel.IsCancellationRequested) return "";
   lock (gate) {
    if (proc == null || proc.HasExited) throw new InvalidOperationException("语音识别服务已退出。");
    proc.StandardInput.WriteLine(wavPath);
    proc.StandardInput.Flush();
    string resp = proc.StandardOutput.ReadLine();
    if (string.IsNullOrWhiteSpace(resp)) throw new InvalidOperationException("语音识别未返回结果。");
    var obj = new JavaScriptSerializer().DeserializeObject(resp) as Dictionary<string, object>;
    if (obj == null) return "";
    if (obj.ContainsKey("ok") && Convert.ToBoolean(obj["ok"])) {
     return obj.ContainsKey("text") ? (Convert.ToString(obj["text"]) ?? "").Trim() : "";
    }
    string err = obj.ContainsKey("error") ? Convert.ToString(obj["error"]) : "识别出错";
    throw new InvalidOperationException(err);
   }
  }

  void StopLocked() {
   ready = false;
   if (proc != null) {
    try {
     if (!proc.HasExited) {
      try { proc.StandardInput.WriteLine("__EXIT__"); proc.StandardInput.Flush(); proc.WaitForExit(800); } catch { }
      if (!proc.HasExited) proc.Kill();
     }
    } catch { }
    finally { proc.Dispose(); proc = null; }
   }
  }

  public void Dispose() {
   lock (gate) StopLocked();
  }
 }
}
