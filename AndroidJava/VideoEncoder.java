package com.mostafa.scenestudio;

import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaFormat;
import android.media.MediaMuxer;

import java.nio.ByteBuffer;
import java.util.HashMap;
import java.util.Map;

// H.264 encoder writing straight into an MP4 with MediaMuxer. Unity has no runtime video writer,
// so this is the piece that turns the rendered frames into a file on the phone.
public class VideoEncoder
{
    private static final Map<Integer, VideoEncoder> LIVE = new HashMap<Integer, VideoEncoder>();
    private static int nextId = 1;
    private static int chosenFormat = MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Planar;

    private MediaCodec codec;
    private MediaMuxer muxer;
    private final MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
    private int track = -1;
    private boolean started = false;
    private String error = "";

    // 19 = I420 planar, 21 = NV12 semi planar; ask the device which it can take
    public static int pickColorFormat()
    {
        try
        {
            MediaCodecInfo info = MediaCodec.createEncoderByType("video/avc").getCodecInfo();
            int[] formats = info.getCapabilitiesForType("video/avc").colorFormats;
            boolean planar = false, semi = false;
            for (int f : formats)
            {
                if (f == MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420SemiPlanar) semi = true;
                if (f == MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Planar) planar = true;
            }
            chosenFormat = semi ? MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420SemiPlanar
                                : MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Planar;
            return chosenFormat;
        }
        catch (Throwable t) { return chosenFormat; }
    }

    public static String open(String path, int width, int height, int fps, int bitrate)
    {
        try
        {
            VideoEncoder e = new VideoEncoder();
            e.start(path, width, height, fps, bitrate);
            int id = nextId++;
            LIVE.put(id, e);
            return id + "";
        }
        catch (Throwable t) { return "ERR " + t.getClass().getSimpleName() + ": " + t.getMessage(); }
    }

    public static String frame(int id, byte[] yuv, long ptsUs)
    {
        VideoEncoder e = LIVE.get(id);
        if (e == null) return "ERR no encoder " + id;
        try { e.push(yuv, ptsUs); return "ok"; }
        catch (Throwable t) { return "ERR " + t.getMessage(); }
    }

    public static String close(int id)
    {
        VideoEncoder e = LIVE.remove(id);
        if (e == null) return "ERR no encoder " + id;
        try { e.finish(); return "ok"; }
        catch (Throwable t) { return "ERR " + t.getMessage(); }
    }

    private void start(String path, int width, int height, int fps, int bitrate) throws Exception
    {
        MediaFormat f = MediaFormat.createVideoFormat("video/avc", width, height);
        f.setInteger(MediaFormat.KEY_COLOR_FORMAT, pickColorFormat());
        f.setInteger(MediaFormat.KEY_BIT_RATE, bitrate);
        f.setInteger(MediaFormat.KEY_FRAME_RATE, fps);
        f.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 1);
        codec = MediaCodec.createEncoderByType("video/avc");
        codec.configure(f, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE);
        codec.start();
        muxer = new MediaMuxer(path, MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
    }

    private void push(byte[] yuv, long ptsUs) throws Exception
    {
        int in = codec.dequeueInputBuffer(20000);
        if (in >= 0)
        {
            ByteBuffer b = codec.getInputBuffer(in);
            b.clear();
            b.put(yuv, 0, Math.min(yuv.length, b.capacity()));
            codec.queueInputBuffer(in, 0, Math.min(yuv.length, b.capacity()), ptsUs, 0);
        }
        drain(false);
    }

    private void drain(boolean endOfStream) throws Exception
    {
        int guard = 0;
        while (guard++ < 200)
        {
            int out = codec.dequeueOutputBuffer(info, endOfStream ? 20000 : 0);
            if (out == MediaCodec.INFO_TRY_AGAIN_LATER) { if (!endOfStream) return; }
            else if (out == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED)
            {
                if (track < 0)
                {
                    track = muxer.addTrack(codec.getOutputFormat());
                    muxer.start();
                    started = true;
                }
            }
            else if (out >= 0)
            {
                ByteBuffer buf = codec.getOutputBuffer(out);
                if (info.size > 0 && started && (info.flags & MediaCodec.BUFFER_FLAG_CODEC_CONFIG) == 0)
                {
                    buf.position(info.offset);
                    buf.limit(info.offset + info.size);
                    muxer.writeSampleData(track, buf, info);
                }
                boolean eos = (info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0;
                codec.releaseOutputBuffer(out, false);
                if (eos) break;
            }
        }
    }

    private void finish() throws Exception
    {
        try
        {
            int in = codec.dequeueInputBuffer(20000);
            if (in >= 0) codec.queueInputBuffer(in, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM);
            drain(true);
        }
        catch (Throwable ignored) { }
        try { codec.stop(); } catch (Throwable ignored) { }
        try { codec.release(); } catch (Throwable ignored) { }
        try { if (started) muxer.stop(); } catch (Throwable ignored) { }
        try { muxer.release(); } catch (Throwable ignored) { }
    }
}
