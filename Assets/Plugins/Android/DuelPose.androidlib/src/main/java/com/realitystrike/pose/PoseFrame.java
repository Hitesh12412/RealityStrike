package com.realitystrike.pose;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;

/** Resize without stretching, then undo the model's right/bottom padding on output. */
final class PoseFrame {
    private static final int LONG_EDGE = 256;
    private static final float MIN_PERSON_SCORE = 0.24f;
    private static final int[] LANDMARKS = {0, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16};

    final int width, height, cols, rows;
    private final int scaledWidth, scaledHeight;
    private final int[] sampleX, sampleY;
    private final ByteBuffer input;

    PoseFrame(int width, int height) {
        this.width = width;
        this.height = height;
        double scale = (double) LONG_EDGE / Math.max(width, height);
        scaledWidth = Math.max(1, (int) Math.round(width * scale));
        scaledHeight = Math.max(1, (int) Math.round(height * scale));
        // MoveNet MultiPose takes a dynamic UINT8 RGB tensor with sides divisible by 32.
        cols = ((scaledWidth + 31) / 32) * 32;
        rows = ((scaledHeight + 31) / 32) * 32;
        input = ByteBuffer.allocateDirect(cols * rows * 3).order(ByteOrder.nativeOrder());
        sampleX = new int[scaledWidth];
        sampleY = new int[scaledHeight];
        for (int x = 0; x < scaledWidth; x++)
            sampleX[x] = 4 * (int) ((x + 0.5) * width / scaledWidth);
        for (int y = 0; y < scaledHeight; y++)
            sampleY[y] = 4 * width * (int) ((y + 0.5) * height / scaledHeight);
    }

    ByteBuffer rgb(byte[] rgba) {
        for (int y = 0; y < scaledHeight; y++) {
            input.position(y * cols * 3);
            for (int x = 0; x < scaledWidth; x++) {
                int p = sampleY[y] + sampleX[x];
                input.put(rgba[p]).put(rgba[p + 1]).put(rgba[p + 2]);
            }
        }
        input.rewind();
        return input;
    }

    int decode(float[][] poses, float[] joints) {
        int people = 0;
        int out = 0;
        for (float[] pose : poses) {
            if (!(pose[55] >= MIN_PERSON_SCORE)) continue;
            for (int joint : LANDMARKS) {
                // MoveNet returns y, x, confidence from the top left. Unity expects
                // x, y, confidence from the bottom left of the unpadded image.
                int j = 3 * joint;
                float y = 1f - pose[j] * rows / scaledHeight;
                float x = pose[j + 1] * cols / scaledWidth;
                float score = pose[j + 2];
                if (!(x >= 0 && x <= 1 && y >= 0 && y <= 1 && score >= 0 && score <= 1)) {
                    x = y = score = 0;
                }
                joints[out++] = x;
                joints[out++] = y;
                joints[out++] = score;
            }
            if (++people == 4) break;
        }
        return people;
    }
}
