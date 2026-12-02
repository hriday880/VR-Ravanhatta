package com.ravanhattavr.recorder;

import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaFormat;
import android.media.MediaMuxer;
import android.media.MediaScannerConnection;
import android.net.Uri;
import android.os.Build;
import android.os.Environment;
import android.os.ParcelFileDescriptor;
import android.provider.MediaStore;
import android.view.Surface;
import java.io.File;
import java.nio.ByteBuffer;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.TimeUnit;

/**
 * Zero-GC hardware-accelerated H.264 MP4 recorder for Meta Quest.
 * Uses a 3-slot DirectByteBuffer ring pool (written directly via native IntPtr from Unity
 * without any byte[] allocation or JNI marshalling) + COLOR_FormatSurface with
 * lockHardwareCanvas(), saving directly into Quest Gallery (DCIM/Camera).
 */
public class QuestVideoRecorder {
    private static final String MIME = "video/avc";
    private static final int SLOT_COUNT = 3;

    private int mWidth = 960;
    private int mHeight = 544;
    private int mFps = 24;

    private MediaCodec mCodec;
    private Surface mInputSurface;
    private MediaMuxer mMuxer;
    private int mTrackIndex = -1;
    private boolean mMuxerStarted = false;
    private volatile boolean mRecording = false;
    private Thread mWorkerThread;

    private final ByteBuffer[] mSlotBuffers = new ByteBuffer[SLOT_COUNT];
    private final ArrayBlockingQueue<Integer> mFreeSlots = new ArrayBlockingQueue<>(SLOT_COUNT);
    private final ArrayBlockingQueue<Integer> mPendingSlots = new ArrayBlockingQueue<>(SLOT_COUNT);

    private Bitmap mFrameBitmap;
    private Paint mDrawPaint;
    private long mFirstPtsUs = -1L;
    private long mLastPtsUs = -1L;

    private String mLastSavedPath = "";
    private String mLastError = "";
    private Uri mMediaStoreUri = null;
    private ParcelFileDescriptor mPfd = null;
    private String mFallbackFilePath = null;

    public synchronized boolean isRecording() {
        return mRecording;
    }

    public synchronized String getLastSavedPath() {
        return mLastSavedPath != null ? mLastSavedPath : "";
    }

    public synchronized String getLastError() {
        return mLastError != null ? mLastError : "";
    }

    public ByteBuffer getDirectBuffer(int slot) {
        if (slot < 0 || slot >= SLOT_COUNT) return null;
        return mSlotBuffers[slot];
    }

    public int acquireFreeSlot() {
        if (!mRecording) return -1;
        Integer s = mFreeSlots.poll();
        return s != null ? s.intValue() : -1;
    }

    public void commitSlot(int slot) {
        if (!mRecording || slot < 0 || slot >= SLOT_COUNT) return;
        if (!mPendingSlots.offer(Integer.valueOf(slot))) {
            mFreeSlots.offer(Integer.valueOf(slot));
        }
    }

    public synchronized boolean start(Context context, int width, int height, int fps) {
        if (mRecording) return true;
        mLastError = "";
        mWidth = Math.max(64, (width + 15) & ~15);
        mHeight = Math.max(64, (height + 15) & ~15);
        mFps = Math.max(12, Math.min(30, fps));
        mTrackIndex = -1;
        mMuxerStarted = false;
        mFirstPtsUs = -1L;
        mLastPtsUs = -1L;
        mFreeSlots.clear();
        mPendingSlots.clear();
        mFallbackFilePath = null;

        int byteCount = mWidth * mHeight * 4;
        for (int i = 0; i < SLOT_COUNT; i++) {
            if (mSlotBuffers[i] == null || mSlotBuffers[i].capacity() != byteCount) {
                mSlotBuffers[i] = ByteBuffer.allocateDirect(byteCount);
            }
            mSlotBuffers[i].clear();
            mFreeSlots.offer(Integer.valueOf(i));
        }

        try {
            MediaFormat format = MediaFormat.createVideoFormat(MIME, mWidth, mHeight);
            format.setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatSurface);
            format.setInteger(MediaFormat.KEY_BIT_RATE, 4200000);
            format.setInteger(MediaFormat.KEY_FRAME_RATE, mFps);
            format.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 1);
            format.setInteger(MediaFormat.KEY_COLOR_STANDARD, MediaFormat.COLOR_STANDARD_BT709);
            format.setInteger(MediaFormat.KEY_COLOR_RANGE, MediaFormat.COLOR_RANGE_LIMITED);
            format.setInteger(MediaFormat.KEY_COLOR_TRANSFER, MediaFormat.COLOR_TRANSFER_SDR_VIDEO);

            mCodec = MediaCodec.createEncoderByType(MIME);
            mCodec.configure(format, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE);
            mInputSurface = mCodec.createInputSurface();
            mCodec.start();

            mFrameBitmap = Bitmap.createBitmap(mWidth, mHeight, Bitmap.Config.ARGB_8888);
            mDrawPaint = new Paint();
            mDrawPaint.setFilterBitmap(false);

            long nowMs = System.currentTimeMillis();
            String stamp = new SimpleDateFormat("yyyyMMdd_HHmmss", Locale.US).format(new Date(nowMs));
            String fileName = "Ravanhatta_Avatar_" + stamp + ".mp4";

            mMediaStoreUri = null;
            mPfd = null;
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q && context != null) {
                ContentResolver resolver = context.getContentResolver();
                ContentValues values = new ContentValues();
                values.put(MediaStore.Video.Media.DISPLAY_NAME, fileName);
                values.put(MediaStore.Video.Media.MIME_TYPE, "video/mp4");
                values.put(MediaStore.Video.Media.RELATIVE_PATH, Environment.DIRECTORY_DCIM + "/Camera");
                values.put(MediaStore.Video.Media.DATE_TAKEN, nowMs);
                values.put(MediaStore.Video.Media.DATE_ADDED, nowMs / 1000L);
                values.put(MediaStore.Video.Media.DATE_MODIFIED, nowMs / 1000L);
                values.put(MediaStore.Video.Media.WIDTH, mWidth);
                values.put(MediaStore.Video.Media.HEIGHT, mHeight);
                values.put(MediaStore.Video.Media.IS_PENDING, 1);
                mMediaStoreUri = resolver.insert(MediaStore.Video.Media.EXTERNAL_CONTENT_URI, values);
                if (mMediaStoreUri != null) {
                    mPfd = resolver.openFileDescriptor(mMediaStoreUri, "rw");
                    if (mPfd == null) {
                        mPfd = resolver.openFileDescriptor(mMediaStoreUri, "w");
                    }
                }
            }

            if (mPfd != null) {
                mMuxer = new MediaMuxer(mPfd.getFileDescriptor(), MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
                mLastSavedPath = "Gallery (DCIM/Camera/" + fileName + ")";
            } else {
                File dir = new File(Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_DCIM), "Camera");
                if (!dir.exists() && !dir.mkdirs() && context != null) {
                    dir = context.getExternalFilesDir(Environment.DIRECTORY_MOVIES);
                }
                if (dir != null && !dir.exists()) dir.mkdirs();
                File outFile = new File(dir != null ? dir : new File("/sdcard/DCIM/Camera"), fileName);
                mMuxer = new MediaMuxer(outFile.getAbsolutePath(), MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
                mFallbackFilePath = outFile.getAbsolutePath();
                mLastSavedPath = outFile.getAbsolutePath();
            }

            mRecording = true;
            final Context appCtx = context != null ? context.getApplicationContext() : null;
            mWorkerThread = new Thread(new Runnable() {
                @Override
                public void run() {
                    encodeLoop(appCtx);
                }
            }, "QuestVideoRecorderThread");
            mWorkerThread.start();
            return true;
        } catch (Throwable t) {
            mLastError = t.getClass().getSimpleName() + ": " + t.getMessage();
            cleanupResources(context);
            mRecording = false;
            return false;
        }
    }

    public synchronized void stop(Context context) {
        if (!mRecording) return;
        mRecording = false;
        if (mWorkerThread != null) {
            try {
                mWorkerThread.join(4500);
            } catch (InterruptedException ignored) {
            }
            mWorkerThread = null;
        }
        cleanupResources(context);
    }

    private void encodeLoop(Context context) {
        MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
        try {
            while (mRecording || !mPendingSlots.isEmpty()) {
                Integer slotObj = mPendingSlots.poll(30, TimeUnit.MILLISECONDS);
                if (slotObj == null) {
                    drainEncoder(info, false);
                    continue;
                }

                int slot = slotObj.intValue();
                if (mFrameBitmap != null && slot >= 0 && slot < SLOT_COUNT && mSlotBuffers[slot] != null) {
                    ByteBuffer buf = mSlotBuffers[slot];
                    buf.rewind();
                    mFrameBitmap.copyPixelsFromBuffer(buf);
                    // Recycle slot immediately once pixels are copied into Bitmap so VR main thread never stalls
                    mFreeSlots.offer(Integer.valueOf(slot));

                    if (mInputSurface != null) {
                        Canvas canvas = lockSurfaceCanvas(mInputSurface);
                        if (canvas != null) {
                            try {
                                canvas.save();
                                canvas.scale(1f, -1f, mWidth * 0.5f, mHeight * 0.5f);
                                canvas.drawBitmap(mFrameBitmap, 0f, 0f, mDrawPaint);
                                canvas.restore();
                            } finally {
                                mInputSurface.unlockCanvasAndPost(canvas);
                            }
                        }
                    }
                } else {
                    mFreeSlots.offer(Integer.valueOf(slot));
                }
                drainEncoder(info, false);
            }

            if (mCodec != null) {
                mCodec.signalEndOfInputStream();
                drainEncoder(info, true);
            }
        } catch (Throwable t) {
            mLastError = "Encode loop: " + t.getMessage();
        }
    }

    private static Canvas lockSurfaceCanvas(Surface surface) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            try {
                return surface.lockHardwareCanvas();
            } catch (Throwable ignored) {
            }
        }
        return surface.lockCanvas(null);
    }

    private void drainEncoder(MediaCodec.BufferInfo info, boolean endOfStream) {
        if (mCodec == null) return;
        long timeoutUs = endOfStream ? 10000L : 0L;
        long frameStepUs = 1000000L / Math.max(12, mFps);
        int maxTries = endOfStream ? 120 : 16;
        int idleTries = 0;

        for (int tries = 0; tries < maxTries; tries++) {
            int outIdx = mCodec.dequeueOutputBuffer(info, timeoutUs);
            if (outIdx == MediaCodec.INFO_TRY_AGAIN_LATER) {
                if (!endOfStream) break;
                idleTries++;
                if (idleTries > 24) break;
            } else if (outIdx == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) {
                if (!mMuxerStarted && mMuxer != null) {
                    mTrackIndex = mMuxer.addTrack(mCodec.getOutputFormat());
                    mMuxer.start();
                    mMuxerStarted = true;
                }
            } else if (outIdx >= 0) {
                idleTries = 0;
                ByteBuffer outBuf = mCodec.getOutputBuffer(outIdx);
                if (outBuf != null && (info.flags & MediaCodec.BUFFER_FLAG_CODEC_CONFIG) == 0 && info.size > 0 && mMuxerStarted) {
                    long pts = info.presentationTimeUs;
                    if (mFirstPtsUs < 0L) {
                        mFirstPtsUs = pts;
                        pts = 0L;
                    } else {
                        pts = pts - mFirstPtsUs;
                        if (pts <= mLastPtsUs) {
                            pts = mLastPtsUs + frameStepUs;
                        }
                    }
                    mLastPtsUs = pts;
                    info.presentationTimeUs = pts;

                    outBuf.position(info.offset);
                    outBuf.limit(info.offset + info.size);
                    mMuxer.writeSampleData(mTrackIndex, outBuf, info);
                }
                mCodec.releaseOutputBuffer(outIdx, false);
                if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) break;
            }
        }
    }

    private void cleanupResources(Context context) {
        try {
            if (mCodec != null) {
                mCodec.stop();
                mCodec.release();
            }
        } catch (Throwable ignored) {
        }
        mCodec = null;

        try {
            if (mInputSurface != null) {
                mInputSurface.release();
            }
        } catch (Throwable ignored) {
        }
        mInputSurface = null;

        if (mFrameBitmap != null) {
            mFrameBitmap.recycle();
            mFrameBitmap = null;
        }
        mDrawPaint = null;

        try {
            if (mMuxer != null) {
                if (mMuxerStarted) mMuxer.stop();
                mMuxer.release();
            }
        } catch (Throwable ignored) {
        }
        mMuxer = null;
        mMuxerStarted = false;

        try {
            if (mPfd != null) mPfd.close();
        } catch (Throwable ignored) {
        }
        mPfd = null;

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q && mMediaStoreUri != null && context != null) {
            try {
                ContentValues done = new ContentValues();
                done.put(MediaStore.Video.Media.IS_PENDING, 0);
                done.put(MediaStore.Video.Media.DURATION, Math.max(100L, mLastPtsUs / 1000L));
                done.put(MediaStore.Video.Media.DATE_MODIFIED, System.currentTimeMillis() / 1000L);
                context.getContentResolver().update(mMediaStoreUri, done, null, null);
            } catch (Throwable ignored) {
            }
        } else if (mFallbackFilePath != null && context != null) {
            try {
                MediaScannerConnection.scanFile(context, new String[]{mFallbackFilePath}, new String[]{"video/mp4"}, null);
            } catch (Throwable ignored) {
            }
        }
        mMediaStoreUri = null;
        mFallbackFilePath = null;
    }
}
