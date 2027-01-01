using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

public class ADOBase : MonoBehaviour
{
    public static scnEditor editor => throw null;
    public static scrConductor conductor => throw null;
    public static scrLevelMaker lm => throw null;
    public static bool isScnGame => throw null;
    public static string levelPath => throw null;
    public static void RestartScene() => throw null;
}

public enum States { Won = 7 }
public enum VisualEffects { Minimum = 0, Full = 1 }
public enum VisualQuality { Low = 10, High = 20 }
public enum HitboxType { None = 0, Kill = 1, Event = 2 }

public class Persistence
{
    public static VisualEffects visualEffects { get => throw null; set => throw null; }
    public static VisualQuality visualQuality { get => throw null; set => throw null; }
}

public class RDC
{
    public static bool auto { get => throw null; set => throw null; }
}

public class PlanetarySystem : ADOBase
{
    public List<scrPlanet> allPlanets;
}

public class scnEditor : ADOBase
{
    public bool playMode => throw null;
    public scrFloor SelectFirstFloor() => throw null;
    public void OpenLevel(string filePath) => throw null;
    public void Play() => throw null;
    public void SwitchToEditMode(bool clsToEditor = false) => throw null;
}

public class scnGame : ADOBase
{
    public static scnGame instance;
    public scrCustomBackgroundSprite custBG;
    public GameObject editorBG;
    public VideoPlayer videoBG;
    // 下面只被补丁用 nameof 引用，参数无关
    public void UpdateVideo() => throw null;
}

public class scrCamera : ADOBase
{
    public static scrCamera instance;
    public Camera BGcam;
    public Camera Bgcamstatic;
    public Camera camobj;
    public Camera Overlaycam;
    public Renderer flashPlusRendererBg;
    public Renderer flashPlusRendererFg;
    // 下面只被补丁用 nameof 引用，参数无关
    public void SetupRTCam() => throw null;
}

public class scrConductor : ADOBase
{
    public bool hasSongStarted;
    public bool isGameWorld;
    public bool separateCountdownTime;
    public double crotchetAtStart;
    public AudioSource song;
    public double songposition_minusi => throw null;
    public float adjustedCountdownTicks => throw null;
}

public class scrController : ADOBase
{
    public static scrController instance => throw null;
    public PlanetarySystem planetarySystem;
    public States currentState;
    public bool paused => throw null;
    // 下面只被补丁用 nameof 引用，参数无关
    public void ShowHitText() => throw null;
    public void ValidInputWasTriggered() => throw null;
}

public class scrCustomBackgroundSprite : ADOBase { }

public abstract class scrDecoration : ADOBase
{
    public ADOFAI.LevelEvent sourceLevelEvent;
    public HitboxType hitbox;
}

public class scrDecorationManager : ADOBase
{
    public static scrDecorationManager instance => throw null;
    public List<scrDecoration> allDecorations;
}

public class scrFloor : ADOBase
{
    public double entryTime;
}

public class scrLevelMaker : ADOBase
{
    public List<scrFloor> listFloors;
}

public class scrPlanet : ADOBase { }

public class scrVfxPlus : ADOBase
{
    public static scrVfxPlus instance => throw null;
    public bool hasPlayed;
    public float vidOffset;
    public VideoPlayer videoBG;
}

namespace ADOFAI
{
    public enum LevelEventType { None = 0 }

    public class LevelEvent
    {
        public LevelEventType eventType;
        public object this[string key] => throw null;
    }
}
