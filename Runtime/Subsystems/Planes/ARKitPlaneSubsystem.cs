using System;
using Unity.Collections;
using Unity.XR.CoreUtils;
using UnityEngine.Scripting;
using UnityEngine.XR.ARSubsystems;
#if UNITY_XR_ARKIT_LOADER_ENABLED
using System.Runtime.InteropServices;
#endif

namespace UnityEngine.XR.ARKit
{
    /// <summary>
    /// The ARKit implementation of the <c>XRPlaneSubsystem</c>. Do not create this directly. Use the <c>SubsystemManager</c> instead.
    /// </summary>
    [Preserve]
    public sealed class ARKitPlaneSubsystem : XRPlaneSubsystem
    {
        class ARKitProvider : Provider
        {
            public override void Destroy() => NativeApi.UnityARKit_Planes_Shutdown();
            public override void Start() => NativeApi.UnityARKit_Planes_Start();
            public override void Stop() => NativeApi.UnityARKit_Planes_Stop();

            /// <summary>
            /// Get the current plane detection mode in use.
            /// </summary>
            public override PlaneDetectionMode currentPlaneDetectionMode => NativeApi.UnityARKit_Planes_GetCurrentPlaneDetectionMode();

            public override XRPlaneGeometry GetPlaneGeometry(TrackableId trackableId)
            {
                var boundary = default(NativeArray<Vector2>);
                CopyBoundary(trackableId, Allocator.Temp, ref boundary);
                return new XRPlaneGeometry(boundary, default, default);
            }

            [Obsolete]
            public override void GetBoundary(
                TrackableId trackableId, Allocator allocator, ref NativeArray<Vector2> boundary)
                => CopyBoundary(trackableId, allocator, ref boundary);

            static unsafe void CopyBoundary(
                TrackableId trackableId, Allocator allocator, ref NativeArray<Vector2> boundary)
            {
                var plane = NativeApi.UnityARKit_Planes_AcquireBoundary(
                    trackableId, out var rotation, out var verticesPtr, out var numPoints);

                try
                {
                    NativeArrayUtils.EnsureExactSize(ref boundary, numPoints, allocator);
                    var positionsIn = (Vector4*)verticesPtr;

                    // Unity is left-handed
                    var inverseYAxisRotation = Quaternion.Inverse(rotation);

                    // Writing in reverse order restores the clockwise winding that ToPlaneSpace flips
                    for (var i = 0; i < numPoints; i++)
                    {
                        boundary[numPoints - 1 - i] = ToPlaneSpace(positionsIn[i], inverseYAxisRotation);
                    }
                }
                finally
                {
                    NativeApi.UnityARKit_Planes_ReleaseBoundary(plane);
                }
            }

            static Vector2 ToPlaneSpace(Vector4 positionIn, Quaternion inverseYAxisRotation)
            {
                // https://developer.apple.com/documentation/arkit/arplanegeometry/2941052-boundaryvertices?language=objc
                // "The owning plane anchor's transform matrix defines the coordinate system for these points."
                // It doesn't explicitly state the y component is zero, but that must be the case if the
                // boundary points are in plane-space. Empirically, it has been true for horizontal and vertical planes.
                // This IS explicitly true for the extents (see above) and would follow the same logic.
                //
                // Boundary vertices are in right-handed coordinates and clockwise winding order. To convert
                // to left-handed, we flip the Z coordinate, but that also flips the winding, so we have to
                // flip the winding back to clockwise by reversing the polygon index.
                var position = new Vector3(positionIn.x, 0.0f, -positionIn.z);

                // accounts for rotationOnYAxis on iOS 16 and newer
                position = inverseYAxisRotation * position;

                return new Vector2(position.x, position.z);
            }

            public override unsafe TrackableChanges<XRPlane> GetChanges(
                XRPlane defaultPlane,
                Allocator allocator)
            {
                void* context = NativeApi.UnityARKit_Planes_AcquireChanges(
                    out void* addedArrayPtr, out int addedLength,
                    out void* updatedArrayPtr, out int updatedLength,
                    out void* removedArrayPtr, out int removedLength,
                    out int elementSize);

                try
                {
                    return new TrackableChanges<XRPlane>(
                        addedArrayPtr, addedLength,
                        updatedArrayPtr, updatedLength,
                        removedArrayPtr, removedLength,
                        defaultPlane, elementSize,
                        allocator);
                }
                finally
                {
                    NativeApi.UnityARKit_Planes_ReleaseChanges(context);
                }
            }

            public override PlaneDetectionMode requestedPlaneDetectionMode
            {
                get => NativeApi.UnityARKit_Planes_GetRequestedPlaneDetectionMode();
                set => NativeApi.UnityARKit_Planes_SetRequestedPlaneDetectionMode(value);
            }
        }

        /// <summary>
        /// Container to wrap the native ARKit APIs needed at registration.
        /// </summary>
        static class NativeApi
        {
#if UNITY_XR_ARKIT_LOADER_ENABLED
            [DllImport("__Internal")]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern unsafe bool UnityARKit_Planes_SupportsClassification();

            [DllImport("__Internal")]
            internal static extern void UnityARKit_Planes_Shutdown();

            [DllImport("__Internal")]
            internal static extern void UnityARKit_Planes_Start();

            [DllImport("__Internal")]
            internal static extern void UnityARKit_Planes_Stop();

            [DllImport("__Internal")]
            internal static extern unsafe void* UnityARKit_Planes_AcquireChanges(
                out void* addedPtr, out int addedLength,
                out void* updatedPtr, out int updatedLength,
                out void* removedPtr, out int removedLength,
                out int elementSize);

            [DllImport("__Internal")]
            internal static extern unsafe void UnityARKit_Planes_ReleaseChanges(void* changes);

            [DllImport("__Internal")]
            internal static extern PlaneDetectionMode UnityARKit_Planes_GetRequestedPlaneDetectionMode();

            [DllImport("__Internal")]
            internal static extern void UnityARKit_Planes_SetRequestedPlaneDetectionMode(PlaneDetectionMode mode);

            [DllImport("__Internal")]
            internal static extern PlaneDetectionMode UnityARKit_Planes_GetCurrentPlaneDetectionMode();

            [DllImport("__Internal")]
            internal static extern unsafe void* UnityARKit_Planes_AcquireBoundary(
                TrackableId trackableId,
                out Quaternion rotation,
                out void* verticesPtr,
                out int numPoints);

            [DllImport("__Internal")]
            internal static extern unsafe void UnityARKit_Planes_ReleaseBoundary(
                void* boundary);
#else
            static readonly string k_ExceptionMsg = "Apple ARKit XR Plug-in Provider not enabled in project settings.";

            internal static bool UnityARKit_Planes_SupportsClassification() => false;

            internal static void UnityARKit_Planes_Shutdown()
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static void UnityARKit_Planes_Start()
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static void UnityARKit_Planes_Stop()
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static unsafe void* UnityARKit_Planes_AcquireChanges(
                out void* addedPtr, out int addedLength,
                out void* updatedPtr, out int updatedLength,
                out void* removedPtr, out int removedLength,
                out int elementSize)
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static unsafe void UnityARKit_Planes_ReleaseChanges(void* changes)
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static PlaneDetectionMode UnityARKit_Planes_GetRequestedPlaneDetectionMode()
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static void UnityARKit_Planes_SetRequestedPlaneDetectionMode(PlaneDetectionMode mode)
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static PlaneDetectionMode UnityARKit_Planes_GetCurrentPlaneDetectionMode()
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static unsafe void* UnityARKit_Planes_AcquireBoundary(
                TrackableId trackableId,
                out Quaternion rotation,
                out void* verticesPtr,
                out int numPoints)
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }

            internal static unsafe void UnityARKit_Planes_ReleaseBoundary(void* boundary)
            {
                throw new NotImplementedException(k_ExceptionMsg);
            }
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void RegisterDescriptor()
        {
            if (!Api.AtLeast11_0())
                return;

            var cinfo = new XRPlaneSubsystemDescriptor.Cinfo
            {
                id = "ARKit-Plane",
                providerType = typeof(ARKitProvider),
                subsystemTypeOverride = typeof(ARKitPlaneSubsystem),
                supportsHorizontalPlaneDetection = true,
                supportsVerticalPlaneDetection = Api.AtLeast11_3(),
                supportsArbitraryPlaneDetection = false,
                supportsBoundaryVerticesDelegate = () => true,
                supportsClassificationDelegate = () => NativeApi.UnityARKit_Planes_SupportsClassification(),
                supportedGeometryDelegate = () => PlaneGeometryType.BoundaryVertices,
            };

            XRPlaneSubsystemDescriptor.Register(cinfo);
        }
    }
}
