package com.realitystrike.pose;

import org.junit.Test;
import java.nio.ByteBuffer;
import java.util.Arrays;

import static org.junit.Assert.*;

public class PoseFrameTest {
    @Test public void rgbaToRgbKeepsTopRowAndPadsBottom() {
        PoseFrame frame = new PoseFrame(256, 144);
        byte[] rgba = new byte[256 * 144 * 4];
        Arrays.fill(rgba, (byte) 255);
        rgba[0] = 11;
        rgba[1] = 22;
        rgba[2] = 33;
        rgba[4] = 44;
        ByteBuffer rgb = frame.rgb(rgba);
        assertEquals(256 * 160 * 3, rgb.remaining());
        assertEquals(11, rgb.get());
        assertEquals(22, rgb.get());
        assertEquals(33, rgb.get());
        assertEquals(44, rgb.get());
        assertEquals(0, rgb.get(144 * 256 * 3));
        assertEquals(0, frame.rgb(rgba).position());
    }

    @Test public void jointsSkipEyesAndEarsAndMapIntoThePreview() {
        PoseFrame frame = new PoseFrame(1280, 720);
        float[] pose = new float[56];
        pose[55] = 0.9f;
        pose[0] = 0.45f;
        pose[1] = 0.7f;
        pose[2] = 0.6f;
        pose[15] = 0.72f;
        pose[16] = 0.4f;
        pose[17] = 0.8f;
        pose[48] = 0.97f; // In the padded strip.
        pose[50] = 0.95f;
        float[] joints = new float[39];
        assertEquals(1, frame.decode(new float[][] {pose}, joints));
        assertArrayEquals(new float[]{0.7f, 0.5f, 0.6f, 0.4f, 0.2f, 0.8f},
                Arrays.copyOf(joints, 6), 0.0001f);
        assertEquals(0f, joints[38], 0f);
    }

    @Test public void limitsPeopleAndDropsEmptyOrUncertainFrames() {
        PoseFrame frame = new PoseFrame(320, 180);
        float[][] poses = new float[6][56];
        float[] joints = new float[4 * 39];
        for (float[] pose : poses) pose[55] = 0.9f;
        assertEquals(4, frame.decode(poses, joints));
        for (float[] pose : poses) pose[55] = 0.08f;
        poses[1][55] = Float.NaN;
        assertEquals(0, frame.decode(poses, joints));
    }
}
