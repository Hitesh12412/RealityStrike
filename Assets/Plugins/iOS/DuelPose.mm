#import <CoreGraphics/CoreGraphics.h>
#import <Foundation/Foundation.h>
#import <Vision/Vision.h>

namespace {
constexpr int maxPlayers = 4;
constexpr int jointCount = 13;
constexpr int stride = jointCount * 3;

struct Result {
    int sequence;
    int count;
    float joints[maxPlayers * stride];
};

// Unity supplies an upright image with RGBA bytes starting at the top left.
// Vision returns normalized positions measured from the bottom left, like Unity.
void detect(NSData *rgba, size_t width, size_t height, Result &result)
{
    CGDataProviderRef data = CGDataProviderCreateWithCFData((__bridge CFDataRef)rgba);
    CGColorSpaceRef rgb = CGColorSpaceCreateDeviceRGB();
    CGImageRef image = CGImageCreate(width, height, 8, 32, width * 4, rgb,
        (CGBitmapInfo)kCGImageAlphaNoneSkipLast | kCGBitmapByteOrder32Big,
        data, nullptr, false, kCGRenderingIntentDefault);
    CGColorSpaceRelease(rgb);
    CGDataProviderRelease(data);
    if (!image) return;

    VNImageRequestHandler *handler = [[VNImageRequestHandler alloc] initWithCGImage:image options:@{}];
    CGImageRelease(image);
    VNDetectHumanBodyPoseRequest *request = [VNDetectHumanBodyPoseRequest new];
    if (![handler performRequests:@[request] error:nil]) return;

    const VNHumanBodyPoseObservationJointName names[jointCount] = {
        VNHumanBodyPoseObservationJointNameNose,
        VNHumanBodyPoseObservationJointNameLeftShoulder, VNHumanBodyPoseObservationJointNameRightShoulder,
        VNHumanBodyPoseObservationJointNameLeftElbow, VNHumanBodyPoseObservationJointNameRightElbow,
        VNHumanBodyPoseObservationJointNameLeftWrist, VNHumanBodyPoseObservationJointNameRightWrist,
        VNHumanBodyPoseObservationJointNameLeftHip, VNHumanBodyPoseObservationJointNameRightHip,
        VNHumanBodyPoseObservationJointNameLeftKnee, VNHumanBodyPoseObservationJointNameRightKnee,
        VNHumanBodyPoseObservationJointNameLeftAnkle, VNHumanBodyPoseObservationJointNameRightAnkle
    };
    for (VNHumanBodyPoseObservation *body in request.results) {
        if (result.count == maxPlayers) break;
        NSDictionary *points = [body recognizedPointsForJointsGroupName:VNHumanBodyPoseObservationJointsGroupNameAll
                                                                   error:nil];
        if (!points) continue;
        float *joints = result.joints + result.count++ * stride;
        for (int i = 0; i < jointCount; ++i) {
            VNRecognizedPoint *point = points[names[i]];
            if (!(point.confidence > 0)) continue;
            CGPoint p = point.location;
            if (!(p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1)) continue;
            joints[3*i] = (float)p.x;
            joints[3*i+1] = (float)p.y;
            joints[3*i+2] = point.confidence;
        }
    }
}
}

// Each camera session has a single result slot. Do not queue frames behind
// inference or overwrite an unconsumed result (including a loss of tracking).
@interface RSDuelPoseSession : NSObject {
@public
    BOOL busy;
    BOOL ready;
    Result result;
}
@end
@implementation RSDuelPoseSession
@end

extern "C" void *RSDuelPoseCreate()
{
    return (__bridge_retained void *)[RSDuelPoseSession new];
}

extern "C" void RSDuelPoseRelease(void *handle)
{
    // An in-flight block owns its session until it finishes. No callbacks into Unity.
    (void)CFBridgingRelease(handle);
}

extern "C" int RSDuelPoseSubmit(void *handle, const uint8_t *pixels, int width, int height, int sequence)
{
    RSDuelPoseSession *session = (__bridge RSDuelPoseSession *)handle;
    if (!session || !pixels || width <= 0 || height <= 0) return 0;
    @synchronized (session) {
        if (session->busy || session->ready) return 0;
        session->busy = YES;
    }
    // The managed buffer can be reused as soon as Submit returns.
    NSData *frame = [[NSData alloc] initWithBytes:pixels length:(size_t)width * height * 4];
    dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
        @autoreleasepool {
            Result output = {};
            output.sequence = sequence;
            if (frame) detect(frame, width, height, output);
            @synchronized (session) {
                session->result = output;
                session->ready = YES;
                session->busy = NO;
            }
        }
    });
    return 1;
}

extern "C" int RSDuelPosePoll(void *handle, float *joints, int *sequence)
{
    RSDuelPoseSession *session = (__bridge RSDuelPoseSession *)handle;
    if (!session || !joints || !sequence) return -1;
    @synchronized (session) {
        if (!session->ready) return -1;
        memcpy(joints, session->result.joints, sizeof(session->result.joints));
        *sequence = session->result.sequence;
        session->ready = NO;
        return session->result.count;
    }
}
