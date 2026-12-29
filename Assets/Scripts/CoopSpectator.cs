using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class Coop
{
    // The session has at most four players, including the local body.
    readonly int[] spectatorTargets = new int[4];
    Camera spectatorCamera;
    Camera gameplayCamera;
    AudioListener gameplayListener;
    MeshRenderer gameplayBody;
    CoopAvatar spectatorBody;
    bool gameplayCameraWasEnabled, gameplayListenerWasEnabled, gameplayBodyWasEnabled;
    int spectatorTarget = -1;

    void LateUpdate()
    {
        if (!Active || !ready || end != "" || !local ||
            !members.TryGetValue(Id, out var me) || me.hp > 0)
        {
            StopSpectating();
            return;
        }

        if (!spectatorCamera && !StartSpectating()) return;

        spectatorBody.Pose(local.transform.position, local.transform.eulerAngles.y, false, true, false);
        int count = 1;
        spectatorTargets[0] = Id;
        for (int id = 0; id < spectatorTargets.Length; id++)
        {
            if (id != Id && members.TryGetValue(id, out var teammate) &&
                teammate.body && teammate.hp > 0 && !teammate.hidden)
                spectatorTargets[count++] = id;
        }

        int index = System.Array.IndexOf(spectatorTargets, spectatorTarget, 0, count);
        if (index < 0) index = 0;
        if (!GameController.IsPaused)
        {
            if (QuimeraControls.Pressed("SpectatorNext")) index = (index + 1) % count;
            else if (QuimeraControls.Pressed("SpectatorPrevious")) index = (index + count - 1) % count;
        }

        spectatorTarget = spectatorTargets[index];
        var target = spectatorTarget == Id ? local.transform : members[spectatorTarget].body;
        var focus = target.position + Vector3.up * (spectatorTarget == Id ? -.45f : .45f);
        var offset = -target.forward * 2.8f + Vector3.up * 1.15f;
        var direction = offset.normalized;
        float distance = offset.magnitude;
        if (Physics.SphereCast(focus, .16f, direction, out var hit, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(.2f, hit.distance - .08f);
        spectatorCamera.transform.SetPositionAndRotation(
            focus + direction * distance, Quaternion.LookRotation(-direction));
    }

    bool StartSpectating()
    {
        gameplayCamera = local.GetComponentInChildren<Camera>();
        if (!gameplayCamera) return false;

        gameplayListener = gameplayCamera.GetComponent<AudioListener>();
        gameplayCameraWasEnabled = gameplayCamera.enabled;
        gameplayListenerWasEnabled = gameplayListener && gameplayListener.enabled;
        gameplayCamera.enabled = false;
        if (gameplayListener) gameplayListener.enabled = false;
        gameplayBody = local.GetComponent<MeshRenderer>();
        gameplayBodyWasEnabled = gameplayBody && gameplayBody.enabled;
        if (gameplayBody) gameplayBody.enabled = false;

        var cameraObject = new GameObject("CoopSpectatorCamera");
        cameraObject.tag = "MainCamera";
        spectatorCamera = cameraObject.AddComponent<Camera>();
        spectatorCamera.CopyFrom(gameplayCamera);
        spectatorCamera.enabled = true;
        cameraObject.AddComponent<AudioListener>();

        spectatorBody = CoopAvatar.Create(Id);
        spectatorBody.transform.SetPositionAndRotation(local.transform.position, local.transform.rotation);
        return true;
    }

    void StopSpectating()
    {
        if (spectatorCamera)
        {
            spectatorCamera.gameObject.SetActive(false);
            Destroy(spectatorCamera.gameObject);
        }
        if (spectatorBody)
        {
            spectatorBody.gameObject.SetActive(false);
            Destroy(spectatorBody.gameObject);
        }
        if (gameplayCamera) gameplayCamera.enabled = gameplayCameraWasEnabled;
        if (gameplayListener) gameplayListener.enabled = gameplayListenerWasEnabled;
        if (gameplayBody) gameplayBody.enabled = gameplayBodyWasEnabled;
        spectatorCamera = null;
        spectatorBody = null;
        gameplayCamera = null;
        gameplayListener = null;
        gameplayBody = null;
        spectatorTarget = -1;
    }

    string SpectatorHint()
    {
        if (!spectatorCamera) return "Caíste · Un compañero puede reanimarte";
        var targetName = spectatorTarget == Id ? "Tu cuerpo" : "Jugador " + (spectatorTarget + 1);
        return targetName + " · " + QuimeraControls.Display("SpectatorPrevious") + " / " + QuimeraControls.Display("SpectatorNext") + " Cambiar vista";
    }
}
