package com.realitystrike.pose;

import android.content.res.AssetManager;
import android.util.Log;

import org.tensorflow.lite.Interpreter;

import java.io.IOException;
import java.io.InputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.channels.Channels;
import java.nio.channels.ReadableByteChannel;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/** Unity sends upright RGBA frames one at a time. Only normalized joints go back. */
public final class DuelPose {
    private final ExecutorService worker = Executors.newSingleThreadExecutor();
    private final AssetManager assets;
    private final float[][][] poses = new float[1][6][56];
    private final float[] joints = new float[4 * 13 * 3];
    private volatile int count = -1;
    private Interpreter interpreter;
    private PoseFrame frame;

    public DuelPose(AssetManager assets) {
        this.assets = assets;
    }

    public int count() { return count; }
    public float[] joints() { return joints; }

    // C# never submits again until it has polled and copied the last result.
    public void submit(byte[] rgba, int width, int height) {
        count = -1;
        worker.execute(() -> {
            try {
                if (interpreter == null) interpreter = loadModel();
                if (frame == null || frame.width != width || frame.height != height) {
                    frame = new PoseFrame(width, height);
                    interpreter.resizeInput(0, new int[]{1, frame.rows, frame.cols, 3});
                    interpreter.allocateTensors();
                }
                interpreter.run(frame.rgb(rgba), poses);
                count = frame.decode(poses[0], joints);
            } catch (IOException | RuntimeException | LinkageError error) {
                Log.e("RealityStrike", "Unable to estimate poses", error);
                count = -2;
            }
        });
    }

    private Interpreter loadModel() throws IOException {
        // The app module may compress assets, so do not depend on openFd/mmap.
        try (InputStream file = assets.open("movenet_multipose.tflite");
             ReadableByteChannel channel = Channels.newChannel(file)) {
            ByteBuffer model = ByteBuffer.allocateDirect(file.available()).order(ByteOrder.nativeOrder());
            while (model.hasRemaining()) {
                if (channel.read(model) < 0) throw new IOException("Incomplete pose model");
            }
            model.rewind();
            return new Interpreter(model, new Interpreter.Options().setNumThreads(2));
        }
    }

    public void close() {
        // Interpreter is single-threaded. Finalize on the same worker after pending work.
        worker.execute(() -> {
            if (interpreter != null) interpreter.close();
        });
        worker.shutdown();
    }
}
