var UberDeviceBridge = {
    // 0 = PC/other, 1 = iOS, 2 = Android (based on browser user agent).
    // Application.isMobilePlatform is unreliable in WebGL (touch-based, not UA),
    // so the device class is detected here instead.
    UberGetDeviceType: function() {
        var ua = navigator.userAgent.toLowerCase();
        if (/iphone|ipod|ipad/.test(ua)) return 1;
        if (navigator.maxTouchPoints > 1 && /macintosh/.test(ua)) return 1; // iPadOS desktop mode
        if (/android/.test(ua)) return 2;
        return 0;
    },

    // Safe-area inset in canvas pixels: 0 = left, 1 = right, 2 = top, 3 = bottom.
    // Screen.safeArea is not populated on WebGL, so the CSS env() values from the
    // viewport (viewport-fit=cover) are forwarded to the game instead. The result
    // uses the same pixel space as Screen.width/Screen.height so the mobile menu
    // insets match a native iOS/Android build.
    UberGetSafeAreaInset: function(side) {
        try {
            if (!document.body) return 0;

            var probe = document.getElementById("uber-safe-area-probe");
            if (!probe) {
                probe = document.createElement("div");
                probe.id = "uber-safe-area-probe";
                probe.style.cssText =
                    "position:fixed;left:0;top:0;width:0;height:0;visibility:hidden;pointer-events:none;" +
                    "padding:env(safe-area-inset-top,0px) env(safe-area-inset-right,0px) " +
                    "env(safe-area-inset-bottom,0px) env(safe-area-inset-left,0px);";
                document.body.appendChild(probe);
            }

            var style = window.getComputedStyle(probe);
            var cssPixels = 0;
            if (side === 0) cssPixels = parseFloat(style.paddingLeft) || 0;
            else if (side === 1) cssPixels = parseFloat(style.paddingRight) || 0;
            else if (side === 2) cssPixels = parseFloat(style.paddingTop) || 0;
            else cssPixels = parseFloat(style.paddingBottom) || 0;

            // Convert CSS pixels to the canvas drawing buffer pixels that Unity reports.
            var canvas = document.getElementById("unity-canvas");
            var scale = (canvas && canvas.clientWidth > 0)
                ? (canvas.width / canvas.clientWidth)
                : (window.devicePixelRatio || 1);

            return Math.round(cssPixels * scale);
        } catch (e) {
            return 0;
        }
    },

    // iOS Safari tap-to-reveal zone: the top strip of the page where taps are consumed by the
    // browser UI instead of reaching the game. The strip is a fixed CSS-pixel height on every
    // iPhone (browser chrome does not scale with the screen), but Unity sees canvas pixels, so
    // it is converted with the canvas' CSS-to-buffer scale (device pixel ratio and any render
    // resolution scaling). The C# side only uses this on iOS (UberGetDeviceType == 1).
    UberGetTopDeadZonePixels: function() {
        try {
            var cssPixels = 28;
            var canvas = document.getElementById("unity-canvas");
            var scale = (canvas && canvas.clientWidth > 0)
                ? (canvas.width / canvas.clientWidth)
                : (window.devicePixelRatio || 1);
            return Math.round(cssPixels * scale);
        } catch (e) {
            return 0;
        }
    },

    // 1 = the physical notch is on the left in landscape, 0 = on the right,
    // -1 = unknown/portrait. iOS reports equal left/right safe-area insets for
    // landscape (notch plus rounded corners), so the menu needs the orientation
    // to pick the notch side, exactly like the native builds do.
    UberGetLandscapeNotchOnLeft: function() {
        try {
            var angle = (typeof window.orientation === "number")
                ? window.orientation
                : (window.screen && window.screen.orientation ? window.screen.orientation.angle : 0);

            if (angle === 90) return 1;
            if (angle === -90 || angle === 270) return 0;
            return -1;
        } catch (e) {
            return -1;
        }
    },


    // iOS: touchstart is no gesture, so unlock again on touchend/click (howler.js style).
    UberWebAudioSetup__deps: ['$WEBAudio'],
    UberWebAudioSetup: function() {
        try {
            if (navigator.audioSession) navigator.audioSession.type = "playback";
        } catch (e) {}

        var unlock = function(ev) {
            try {
                if (!WEBAudio || !WEBAudio.audioContext) return;
                var ctx = WEBAudio.audioContext;
                if (ctx.state !== "running" && ctx.state !== "closed") {
                    var p = ctx.resume();
                    if (p && typeof p.then === "function") {
                        p.catch(function() {
                        });
                    }
                    var src = ctx.createBufferSource();
                    src.buffer = ctx.createBuffer(1, 1, 22050);
                    src.connect(ctx.destination);
                    src.start(0);
                }
                var cache = WEBAudio.audioCache;
                if (cache) {
                    while (cache.length < 20) cache.push(new Audio());
                    for (var i = 0; i < cache.length; i++) {
                        if (!cache[i].uberUnlocked) {
                            cache[i].autoplay = false;
                            cache[i].load();
                            cache[i].uberUnlocked = true;
                        }
                    }
                }
            } catch (e) {
            }
        };

        var events = ["touchend", "pointerup", "click", "keydown", "focus"];
        for (var i = 0; i < events.length; i++) {
            window.addEventListener(events[i], unlock, true);
        }
        document.addEventListener("visibilitychange", function(ev) {
            if (!document.hidden) unlock(ev);
        });
        window.addEventListener("pageshow", function(ev) {
            if (ev.persisted) {
                setTimeout(unlock, 0);
                setTimeout(unlock, 250);
            }
        });
    },

    // Open a URL in a new browser tab. Application.OpenURL is unreliable on
    // WebGL (often swallowed by popup blockers). window.open within the click
    // gesture normally works. If it is blocked (iOS Safari blocks it because
    // Unity IMGUI callbacks run outside the browser's user-activation window),
    // show a real link overlay so the player's tap is a genuine user gesture.
    UberOpenUrl: function(url, labelPtr) {
        var target = UTF8ToString(url);
        var label = labelPtr ? UTF8ToString(labelPtr) : "";
        try {
            var win = window.open(target, "_blank");
            if (win) return;
        } catch (e) {
        }

        var existing = document.getElementById("uber-open-url-overlay");
        if (existing) existing.parentNode.removeChild(existing);

        var overlay = document.createElement("div");
        overlay.id = "uber-open-url-overlay";
        overlay.style.cssText = "position:fixed;inset:0;background:rgba(0,0,0,0.85);z-index:999999;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:16px;font-family:sans-serif;";

        var msg = document.createElement("div");
        msg.textContent = label || "Tap below to open the link in a new tab";
        msg.style.cssText = "color:#fff;font-size:16px;text-align:center;padding:0 24px;";

        var link = document.createElement("a");
        link.href = target;
        link.target = "_blank";
        link.rel = "noopener noreferrer";
        link.textContent = "OPEN LINK";
        link.style.cssText = "display:inline-block;background:#1a73e8;color:#fff;font-size:18px;font-weight:bold;padding:14px 28px;border-radius:8px;text-decoration:none;";
        link.addEventListener("click", function() {
            if (overlay.parentNode) overlay.parentNode.removeChild(overlay);
        });

        var cancel = document.createElement("button");
        cancel.textContent = "Cancel";
        cancel.style.cssText = "background:transparent;border:1px solid #888;color:#ccc;font-size:14px;padding:8px 18px;border-radius:8px;";
        cancel.onclick = function() { if (overlay.parentNode) overlay.parentNode.removeChild(overlay); };

        overlay.appendChild(msg);
        overlay.appendChild(link);
        overlay.appendChild(cancel);
        document.body.appendChild(overlay);

    },

    // Fingers on the canvas, oldest first. See UberReadTouches.
    $UberTouches: { fingers: null, nextId: 1 },

    // Touch input for TouchSource.cs. Unity's own Input.touches mixes up fingers (see there), but
    // the browser's identifier is unique among the fingers on the screen, so each finger is
    // followed by it here and gets an id that is never used again.
    // Writes 6 floats per finger: id, phase (0 = Began, 1 = Moved or resting, 3 = Ended), x, y and
    // the x, y of the last read. Positions are 0-1 on the canvas, from the top left.
    // Every finger gets its Began and its Ended in separate reads, also for a very short tap.
    UberReadTouches__deps: ['$UberTouches'],
    UberReadTouches: function(buffer, maxTouches, afterGap) {
        var state = UberTouches;

        if (!state.fingers) {
            state.fingers = [];

            var onTouch = function(e) {
                var canvas = document.getElementById("unity-canvas");
                if (!canvas) return;
                var rect = canvas.getBoundingClientRect();
                var starts = e.type === "touchstart";
                var ends = e.type === "touchend" || e.type === "touchcancel";
                var i, j, f;

                for (i = 0; i < e.changedTouches.length; i++) {
                    var t = e.changedTouches[i];
                    if (t.target !== canvas) continue;

                    f = null;
                    for (j = 0; j < state.fingers.length; j++) {
                        if (!state.fingers[j].ended && state.fingers[j].identifier === t.identifier) f = state.fingers[j];
                    }

                    if (ends) {
                        if (f) f.ended = true;
                        continue;
                    }

                    // Whole CSS pixels, like Unity.
                    var x = ((t.clientX - rect.left) | 0) / rect.width;
                    var y = ((t.clientY - rect.top) | 0) / rect.height;
                    if (f && !starts) {
                        f.x = x;
                        f.y = y;
                    } else {
                        if (f) f.ended = true;
                        state.fingers.push({ id: state.nextId++, identifier: t.identifier, x: x, y: y, lastX: x, lastY: y, began: false, ended: false });
                    }
                }

                // A finger that the browser no longer lists is gone, even if its touchend got lost.
                for (i = 0; i < state.fingers.length; i++) {
                    f = state.fingers[i];
                    var listed = false;
                    for (j = 0; j < e.touches.length; j++) {
                        if (e.touches[j].identifier === f.identifier) listed = true;
                    }
                    if (!listed) f.ended = true;
                }
            };

            // Capture on window: runs before Unity's handler, which runs a frame inside the event.
            var events = ["touchstart", "touchmove", "touchend", "touchcancel"];
            for (var k = 0; k < events.length; k++) {
                window.addEventListener(events[k], onTouch, { capture: true, passive: true });
            }
            document.addEventListener("visibilitychange", function() {
                if (!document.hidden) return;
                for (var i = 0; i < state.fingers.length; i++) state.fingers[i].ended = true;
            });
        }

        var kept = [];
        var count = 0;
        for (var n = 0; n < state.fingers.length; n++) {
            var finger = state.fingers[n];
            if (afterGap && finger.ended && !finger.began) continue;
            if (count >= maxTouches) {
                kept.push(finger);
                continue;
            }

            var phase = !finger.began ? 0 : finger.ended ? 3 : 1;
            var o = (buffer >> 2) + count * 6;
            HEAPF32[o] = finger.id;
            HEAPF32[o + 1] = phase;
            HEAPF32[o + 2] = phase === 1 ? finger.x : finger.lastX;
            HEAPF32[o + 3] = phase === 1 ? finger.y : finger.lastY;
            HEAPF32[o + 4] = finger.lastX;
            HEAPF32[o + 5] = finger.lastY;
            count++;

            finger.began = true;
            if (phase === 1) {
                finger.lastX = finger.x;
                finger.lastY = finger.y;
            }
            if (phase !== 3) kept.push(finger);
        }
        state.fingers = kept;
        return count;
    },

    // Mobile WebGL keyboard lives in Keyboard.jslib (UberOpenTextKeyboard,
    // UberAddKeyboardLayout, UberLoadKeyboardLayout, UberCloseKeyboard).

};


mergeInto(LibraryManager.library, UberDeviceBridge);
