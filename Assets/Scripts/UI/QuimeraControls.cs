using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Keyboard and mouse preferences are local to each player.
public static class QuimeraControls
{
    sealed class Binding
    {
        public readonly string id, label, action, part, fallback;
        public Binding(string id, string label, string action, string part, string fallback)
        { this.id=id; this.label=label; this.action=action; this.part=part; this.fallback=fallback; }
        public string Path => PlayerPrefs.GetString("QuimeraKey."+id, fallback);
    }
    static readonly Binding[] padBindings = {
        new Binding("padJump","Saltar","Jump",null,"<Gamepad>/buttonSouth"),
        new Binding("padSprint","Correr","Sprint",null,"<Gamepad>/leftStickPress"),
        new Binding("padCrouch","Agacharse","Crouch",null,"<Gamepad>/buttonEast"),
        new Binding("padInteract","Interactuar / cerrar carta","Interact",null,"<Gamepad>/buttonNorth"),
        new Binding("padLight","Linterna","Flashlight",null,"<Gamepad>/dpad/up"),
        new Binding("padFlash","Destello","Attack",null,"<Gamepad>/rightTrigger"),
        new Binding("padRecharge","Recargar / reanimar","Recharge",null,"<Gamepad>/buttonWest"),
        new Binding("padPause","Pausar","Pause",null,"<Gamepad>/start"),
        new Binding("padLeft","Cámara anterior","SpectatorPrevious",null,"<Gamepad>/dpad/left"),
        new Binding("padRight","Cámara siguiente","SpectatorNext",null,"<Gamepad>/dpad/right")
    };
    static bool padCapture;
    static Binding[] CurrentBindings => PadMenu.UsingPad ? padBindings : bindings;
    static Binding[] CaptureBindings => padCapture ? padBindings : bindings;
    static readonly Binding[] bindings = {
        new Binding("up","Avanzar","Move","up","<Keyboard>/w"),
        new Binding("down","Retroceder","Move","down","<Keyboard>/s"),
        new Binding("left","Izquierda","Move","left","<Keyboard>/a"),
        new Binding("right","Derecha","Move","right","<Keyboard>/d"),
        new Binding("jump","Saltar","Jump",null,"<Keyboard>/space"),
        new Binding("sprint","Correr","Sprint",null,"<Keyboard>/leftShift"),
        new Binding("crouch","Agacharse","Crouch",null,"<Keyboard>/c"),
        new Binding("interact","Interactuar / cerrar carta","Interact",null,"<Keyboard>/e"),
        new Binding("light","Linterna","Flashlight",null,"<Keyboard>/f"),
        new Binding("flash","Destello","Attack",null,"<Mouse>/leftButton"),
        new Binding("recharge","Recargar / reanimar","Recharge",null,"<Keyboard>/r"),
        new Binding("pause","Pausar","Pause",null,"<Keyboard>/escape"),
        new Binding("previous","Anterior","Previous",null,"<Keyboard>/1"),
        new Binding("next","Siguiente","Next",null,"<Keyboard>/2"),
        new Binding("viewLeft","Cámara anterior","SpectatorPrevious",null,"<Keyboard>/leftArrow"),
        new Binding("viewRight","Cámara siguiente","SpectatorNext",null,"<Keyboard>/rightArrow")
    };
    static readonly Key[] specialKeys = { Key.NumpadPlus, Key.NumpadMinus, Key.NumpadMultiply,
        Key.NumpadDivide, Key.NumpadEquals, Key.NumpadPeriod, Key.NumpadEnter,
        Key.ContextMenu, Key.Slash, Key.Minus, Key.Equals };
    static int waiting=-1;
    static bool armed;
    static string notice="";
    static int noticeRow=-1;
    static InputActionAsset active;
    public static event Action BindingsChanged;
    public static bool Capturing => waiting>=0;

    public static void Apply(InputActionAsset asset)
    {
        if (!asset) return;
        active=asset;
        ApplySet(asset, bindings, false);
        ApplySet(asset, padBindings, true);
    }

    static void ApplySet(InputActionAsset asset, Binding[] set, bool gamepad)
    {
        foreach(var b in set)
        {
            var a=asset.FindAction("Player/"+b.action, false);
            if(a==null)continue;
            for(int i=0;i<a.bindings.Count;i++)
            {
                var x=a.bindings[i];
                if(x.isComposite || (b.part!=null && (!x.isPartOfComposite || x.name!=b.part)) ||
                   (b.part==null && x.isPartOfComposite))continue;
                if(x.path!=null && (gamepad ? x.path.StartsWith("<Gamepad>/") : x.path.StartsWith("<Keyboard>/") || x.path.StartsWith("<Mouse>/")))
                { a.ApplyBindingOverride(i, b.Path); break; }
            }
        }
    }
    public static InputAction Resolve(InputAction original)
    {
        if(original==null)return null;
        return active ? active.FindAction(original.id) ?? original : original;
    }
    public static string Display(string action)
    {
        foreach(var b in CurrentBindings) if(b.action==action && b.part==null) return ShortName(b.Path);
        return action;
    }
    public static string SpriteTag(string action)
    {
        foreach(var b in CurrentBindings) if(b.action==action && b.part==null)
        {
            string name=SpriteMap.ForControl(ControlName(b.Path));
            return string.IsNullOrEmpty(name) ? "["+ShortName(b.Path)+"]" : "<sprite name=\""+name+"\">";
        }
        return "["+action+"]";
    }
    public static bool Pressed(string action, bool held=false)
    {
        return PressedIn(bindings, action, held) || PressedIn(padBindings, action, held);
    }

    static bool PressedIn(Binding[] set, string action, bool held)
    {
        foreach(var binding in set)
        {
            if(binding.action!=action || binding.part!=null)continue;
            var control=InputSystem.FindControl(binding.Path) as ButtonControl;
            return control!=null && (held ? control.isPressed : control.wasPressedThisFrame);
        }
        return false;
    }

    static string ControlName(string path)
    {
        string part=path.Substring(path.IndexOf('/')+1);
        return part.Replace("dpad/", "dpad");
    }

    static string ShortName(string path)
    {
        string key=ControlName(path);
        switch(key){case "buttonSouth":return "A";case "buttonEast":return "B";
            case "buttonWest":return "X";case "buttonNorth":return "Y";case "start":return "Menú";
            case "leftStickPress":return "L3";case "rightStickPress":return "R3";
            case "leftShoulder":return "LB";case "rightShoulder":return "RB";
            case "leftTrigger":return "LT";case "rightTrigger":return "RT";
            case "dpadup":return "Cruceta ↑";case "dpaddown":return "Cruceta ↓";
            case "dpadleft":return "Cruceta ←";case "dpadright":return "Cruceta →";
            case "leftShift":return "Shift izq.";case "rightShift":return "Shift der.";
            case "leftCtrl":return "Ctrl izq.";case "rightCtrl":return "Ctrl der.";
            case "leftButton":return "Mouse izq.";case "rightButton":return "Mouse der.";
            case "middleButton":return "Mouse central";case "space":return "Espacio";
            case "escape":return "Esc";case "leftAlt":return "Alt izq.";case "rightAlt":return "Alt der.";
            case "delete":return "Supr";case "pageUp":return "Re Pág";case "pageDown":return "Av Pág";
            case "backquote":return "`";case "equals":return "=";case "period":return ".";
            case "numpadPlus":return "+ (num)";case "numpadMinus":return "- (num)";
            case "numpadMultiply":return "* (num)";case "numpadDivide":return "/ (num)";
            case "numpadEnter":return "Enter (num)";case "numpadEquals":return "= (num)";
            case "numpadPeriod":return ". (num)";case "contextMenu":return "Menú";
            case "capsLock":return "Bloq Mayús";default:return key.ToUpperInvariant();}
    }
    static void DrawIcon(Rect rect,string path)
    {
        var atlas=TMP_Settings.defaultSpriteAsset;
        string key=ControlName(path);
        string name=SpriteMap.ForControl(key);
        if (atlas && name != null && atlas.GetSpriteIndexFromName(name) < 0)
            foreach (var fallback in atlas.fallbackSpriteAssets)
                if (fallback && fallback.GetSpriteIndexFromName(name) >= 0) { atlas = fallback; break; }
        if (atlas && !string.IsNullOrEmpty(name) && atlas.spriteSheet)
        {
            int index=atlas.GetSpriteIndexFromName(name);
            if(index>=0 && index<atlas.spriteCharacterTable.Count)
            {
                var r=atlas.spriteCharacterTable[index].glyph.glyphRect;
                var tex=atlas.spriteSheet;
                GUI.DrawTextureWithTexCoords(rect,tex,new Rect((float)r.x/tex.width,(float)r.y/tex.height,(float)r.width/tex.width,(float)r.height/tex.height));
                return;
            }
        }
        // Some keys have no matching sprite in the atlas. Keep the key visible.
        GUI.Box(rect, ShortName(path), new GUIStyle(GUI.skin.box) { alignment=TextAnchor.MiddleCenter, fontSize=9, wordWrap=true });
    }
    public static void UpdateCapture()
    {
        if(waiting<0)return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        { waiting=-1; notice="Cambio cancelado"; return; }
        if (padCapture)
        {
            var pad = Gamepad.current;
            if (pad == null) { Cancel(); return; }
            bool held = false;
            foreach (var control in pad.allControls)
            {
                if (!(control is ButtonControl button) || (button.parent != pad && button.parent != pad.dpad)) continue;
                if (button == pad.dpad) continue;
                held |= button.isPressed;
                if (!armed || !button.wasPressedThisFrame) continue;
                Assign("<Gamepad>/" + (button.parent == pad.dpad ? "dpad/" : "") + button.name);
                return;
            }
            if (!held) armed = true;
            return;
        }
        var keyboard=Keyboard.current;
        if(!armed)
        {
            bool pressed=keyboard!=null && keyboard.anyKey.isPressed;
            if(Mouse.current!=null)pressed|=Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed;
            if(!pressed)armed=true;
            return;
        }
        if(keyboard!=null)
        {
            if(keyboard.escapeKey.wasPressedThisFrame){waiting=-1;notice="Cambio cancelado";return;}
            // Check dedicated keys first; a simultaneous modifier must not mask them.
            foreach (var code in specialKeys)
            {
                var key = keyboard[code];
                if (key != null && key.wasPressedThisFrame)
                { Assign("<Keyboard>/" + key.name); return; }
            }
            foreach(var key in keyboard.allKeys) if(key.wasPressedThisFrame)
            { Assign("<Keyboard>/"+key.name); return; }
        }
        if(Mouse.current!=null)
        {
            if(Mouse.current.leftButton.wasPressedThisFrame)Assign("<Mouse>/leftButton");
            else if(Mouse.current.rightButton.wasPressedThisFrame)Assign("<Mouse>/rightButton");
            else if(Mouse.current.middleButton.wasPressedThisFrame)Assign("<Mouse>/middleButton");
        }
    }
    static void Assign(string path)
    {
        var selected=CaptureBindings[waiting];
        foreach(var other in CaptureBindings) if(other!=selected && string.Equals(other.Path,path,StringComparison.OrdinalIgnoreCase))
        { notice="Esa tecla ya está en uso por: " + other.label + "."; noticeRow=waiting; waiting=-1; return; }
        // The Input System also has secondary keyboard bindings, such as arrow keys.
        if (active)
            foreach(var other in CaptureBindings)
            {
                if(other==selected)continue;
                var action=active.FindAction("Player/"+other.action,false);
                if(action==null)continue;
                foreach(var binding in action.bindings)
                {
                    if(other.part!=null && binding.name!=other.part)continue;
                    if(!binding.isComposite && string.Equals(binding.effectivePath,path,StringComparison.OrdinalIgnoreCase))
                    { notice="Esa tecla ya está en uso por: " + other.label + "."; noticeRow=waiting; waiting=-1; return; }
                }
            }
        PlayerPrefs.SetString("QuimeraKey."+selected.id,path);
        PlayerPrefs.Save();
        if(active)Apply(active);
        notice="Tecla guardada"; noticeRow=waiting; waiting=-1;
        BindingsChanged?.Invoke();
    }
    public static void Cancel(){waiting=-1;}
    public static void Draw(GUIStyle button,GUIStyle body)
    {
        var visible = Capturing ? CaptureBindings : CurrentBindings;
        bool showPad = visible == padBindings;
        GUILayout.Label(showPad ? "Mando · Stick izquierdo para navegar, A para elegir, stick derecho para desplazar. Esc cancela la captura."
            : "Teclado y ratón · Elegí una acción y presioná la tecla. Esc cancela.", body);
        if (showPad) GUILayout.Label("Moverse con el stick izquierdo y mirar con el stick derecho.", body);
        if(!string.IsNullOrEmpty(notice))GUILayout.Label(notice,body);
        for(int i=0;i<visible.Length;i++)
        {
            var b=visible[i];
            GUILayout.BeginHorizontal();
            var icon=GUILayoutUtility.GetRect(38,38,GUILayout.Width(38),GUILayout.Height(38));
            if(Event.current.type==EventType.Repaint)DrawIcon(icon,b.Path);
            string text=b.label+"   ·   "+(waiting==i?"Presioná una tecla…":ShortName(b.Path));
            if(PadMenu.LayoutButton(text,button)){waiting=i;padCapture=showPad;armed=false;notice="";noticeRow=-1;}
            GUILayout.EndHorizontal();
            if(noticeRow==i && !string.IsNullOrEmpty(notice)) GUILayout.Label(notice,body);
        }
        if(PadMenu.LayoutButton("Restablecer teclas",button))
        {
            foreach(var b in visible)PlayerPrefs.DeleteKey("QuimeraKey."+b.id);
            PlayerPrefs.Save();if(active)Apply(active);waiting=-1;noticeRow=-1;notice="Teclas restablecidas"; BindingsChanged?.Invoke();
        }
    }
}
