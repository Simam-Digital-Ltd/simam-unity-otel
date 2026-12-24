using System;
using UnityEditor;

namespace Simam.Otel.Editor
{
    [CustomEditor(typeof(SimamOtelSettings))]
    internal sealed class SimamOtelSettingsEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var settings = (SimamOtelSettings)target;

            var problem = EndpointProblem(settings.Endpoint);
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Error);

            if (settings.Headers.Count > 0)
            {
                EditorGUILayout.HelpBox(
                    "Headers saved here ship in the build and can be read by anyone who has it. For a real key, call "
                    + "SetHeader while the app runs, and don't commit this asset with one in it.", MessageType.Warning);
            }

            if (settings.RecordContentNames)
            {
                EditorGUILayout.HelpBox(
                    "Scene names and Addressables keys will be sent. Check that your privacy notice covers it.", MessageType.Info);
            }

            if (settings.RecordDeviceModel)
            {
                EditorGUILayout.HelpBox(
                    "The device model will be sent. Check that your privacy notice covers it.", MessageType.Info);
            }
        }

        internal static string EndpointProblem(string endpoint)
        {
            try
            {
                OtlpEndpoint.Traces(endpoint);
                return null;
            }
            catch (ArgumentException exception)
            {
                return exception.Message;
            }
        }
    }
}
