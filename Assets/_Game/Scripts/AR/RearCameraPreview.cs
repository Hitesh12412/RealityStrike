using UnityEngine;
using UnityEngine.UI;

namespace RealityStrike.AR
{
    // Only a local camera duel requests a transient copy of the preview.
    internal sealed class RearCameraPreview
    {
        readonly RawImage image;
        readonly WebCamTexture stream;
        readonly RectTransform frame;
        bool streaming;
        float deadline;
        int angle, width, height;
        bool mirrored;
        Vector2 viewport;

        public bool Ready => image.enabled;
        public bool TimedOut => streaming && Time.realtimeSinceStartup > deadline;

        public static RearCameraPreview Open(RawImage image)
        {
            foreach (var device in WebCamTexture.devices)
                if (!device.isFrontFacing)
                    return new RearCameraPreview(image, device.name);
            return null;
        }

        RearCameraPreview(RawImage image, string device)
        {
            this.image = image;
            frame = (RectTransform)image.transform.parent;
            image.enabled = false;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition3D = Vector3.zero;
            stream = new WebCamTexture(device, 1280, 720, 30);
            image.texture = stream;
        }

        public void SetStreaming(bool active)
        {
            if (streaming == active) return;
            streaming = active;
            image.enabled = false;
            if (active)
            {
                stream.Play();
                deadline = Time.realtimeSinceStartup + 8f;
            }
            else
                stream.Stop();
        }

        public void Update()
        {
            if (!streaming || !stream.didUpdateThisFrame || stream.width <= 16 || stream.height <= 16) return;
            if (frame.rect.width <= 0 || frame.rect.height <= 0) return;

            deadline = Time.realtimeSinceStartup + 2f;
            if (Ready && viewport == frame.rect.size && angle == stream.videoRotationAngle &&
                mirrored == stream.videoVerticallyMirrored && width == stream.width && height == stream.height)
                return;

            angle = stream.videoRotationAngle;
            mirrored = stream.videoVerticallyMirrored;
            width = stream.width;
            height = stream.height;
            viewport = frame.rect.size;

            // Crop symmetrically in the source orientation before rotating into the viewport.
            var size = angle % 180 == 0 ? viewport : new Vector2(viewport.y, viewport.x);
            var aspectRatio = size.x * height / (size.y * width);
            var u = Mathf.Min(1f, aspectRatio);
            var v = Mathf.Min(1f, 1f / aspectRatio) * (mirrored ? -1f : 1f);
            image.uvRect = new Rect((1f - u) / 2f, (1f - v) / 2f, u, v);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            image.enabled = true;
        }

        public void Track(DuelPoseFeed feed)
        {
            if (Ready && streaming) feed.Update(stream, viewport, angle, image.uvRect);
        }

        public void Close()
        {
            if (image)
            {
                image.enabled = false;
                image.texture = null;
            }
            if (!stream) return;
            if (streaming) stream.Stop();
            Object.Destroy(stream);
        }
    }
}
