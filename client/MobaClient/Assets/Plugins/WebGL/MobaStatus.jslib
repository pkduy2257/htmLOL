// WebGL JS bridge: exports window.__moba, window.__mobaPerf, and provides safe non-blocking
// EXT_disjoint_timer_query_webgl2 GPU frame time measurement [STEP-06A Leverage 7].
mergeInto(LibraryManager.library, {
    MobaReport: function (jsonPointer) {
        try {
            window.__moba = JSON.parse(UTF8ToString(jsonPointer));
        } catch (error) {
            window.__moba = { reportError: String(error) };
        }
    },

    MobaReportPerf: function (jsonPointer) {
        try {
            window.__mobaPerf = JSON.parse(UTF8ToString(jsonPointer));
        } catch (error) {
            window.__mobaPerf = { reportError: String(error) };
        }
    },

    MobaGpuTimerInit: function () {
        try {
            if (typeof GLctx === 'undefined' || !GLctx) return 0;
            if (!window.__mobaGpuTimer) {
                var ext = GLctx.getExtension('EXT_disjoint_timer_query_webgl2');
                window.__mobaGpuTimer = {
                    ext: ext || null,
                    active: null,
                    pending: [],
                    lastMs: -1.0,
                    supported: !!ext
                };
            }
            return window.__mobaGpuTimer.supported ? 1 : 0;
        } catch (e) {
            return 0;
        }
    },

    MobaGpuTimerBegin: function () {
        try {
            var t = window.__mobaGpuTimer;
            if (!t || !t.supported || !t.ext || typeof GLctx === 'undefined' || !GLctx) return;
            // Poll completed queries first (strictly non-blocking, zero GPU flush)
            var disjoint = GLctx.getParameter(t.ext.GPU_DISJOINT_EXT);
            while (t.pending.length > 0) {
                var q = t.pending[0];
                var avail = GLctx.getQueryParameter(q, GLctx.QUERY_RESULT_AVAILABLE);
                if (!avail) break;
                t.pending.shift();
                if (!disjoint) {
                    var ns = GLctx.getQueryParameter(q, GLctx.QUERY_RESULT);
                    if (typeof ns === 'number' && ns >= 0) {
                        t.lastMs = ns / 1000000.0;
                    }
                }
                GLctx.deleteQuery(q);
            }
            if (t.active || t.pending.length >= 4) return;
            var query = GLctx.createQuery();
            if (!query) return;
            GLctx.beginQuery(t.ext.TIME_ELAPSED_EXT, query);
            t.active = query;
        } catch (e) {
            // Safely disable on any driver quirk so WebGL console stays 100% clean
            if (window.__mobaGpuTimer) {
                window.__mobaGpuTimer.supported = false;
                window.__mobaGpuTimer.active = null;
            }
        }
    },

    MobaGpuTimerEnd: function () {
        try {
            var t = window.__mobaGpuTimer;
            if (!t || !t.supported || !t.ext || !t.active || typeof GLctx === 'undefined' || !GLctx) return;
            GLctx.endQuery(t.ext.TIME_ELAPSED_EXT);
            t.pending.push(t.active);
            t.active = null;
        } catch (e) {
            if (window.__mobaGpuTimer) {
                window.__mobaGpuTimer.supported = false;
                window.__mobaGpuTimer.active = null;
            }
        }
    },

    MobaGpuTimerGetLastMs: function () {
        try {
            var t = window.__mobaGpuTimer;
            return (t && t.supported && t.lastMs >= 0) ? t.lastMs : -1.0;
        } catch (e) {
            return -1.0;
        }
    }
});
