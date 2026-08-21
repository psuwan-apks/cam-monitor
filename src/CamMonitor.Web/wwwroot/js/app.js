/**
 * VisionGuard AI - IP Camera Monitor & AI Analytics Web View Controller
 * Stream type support:
 *   0 = Synthetic   → server MJPEG (<img>)
 *   1 = HTTP MJPEG  → server MJPEG proxy (<img>)
 *   2 = RTSP        → server FFmpeg→MJPEG (<img>)
 *   3 = HLS         → browser hls.js (<video>)
 */

document.addEventListener('DOMContentLoaded', () => {
    // App State
    let cameras = [];
    let layouts = [];
    let currentLayout = '2x2';
    let gridPageOffset = 0;
    let singleCamSelectedId = null;
    let aiConfigs = [];
    let detectionEvents = [];
    let hubConnection = null;
    let activeAiCameraId = 1;
    let aiTelemetryTimer = null;

    // DOM Elements
    const navItems = document.querySelectorAll('.nav-item');
    const tabPages = document.querySelectorAll('.tab-page');
    const pageTitle = document.getElementById('pageTitle');
    const pageSubtitle = document.getElementById('pageSubtitle');

    const videoGrid = document.getElementById('videoGrid');
    const layoutPresetSelect = document.getElementById('layoutPresetSelect');
    const cameraCardsContainer = document.getElementById('cameraCardsContainer');
    const logsTableBody = document.getElementById('logsTableBody');
    const navAlertCount = document.getElementById('navAlertCount');

    // Modals
    const cameraModal = document.getElementById('cameraModal');
    const snapshotModal = document.getElementById('snapshotModal');
    const cameraForm = document.getElementById('cameraForm');

    // -----------------------------------------------------------------------
    // Initialization
    // -----------------------------------------------------------------------
    async function init() {
        setupNavigation();
        setupEvents();
        initSignalR();
        await loadCameras();
        await loadLayouts();
        await loadAiConfigs();
        await loadEventLogs();
        renderGrid();
        renderCameraSetupCards();
        populateAiCameraDropdown();
        startTelemetryPolling();
    }

    // -----------------------------------------------------------------------
    // Navigation & Tabs
    // -----------------------------------------------------------------------
    function setupNavigation() {
        navItems.forEach(item => {
            item.addEventListener('click', (e) => {
                e.preventDefault();
                const targetTab = item.getAttribute('data-tab');

                navItems.forEach(n => n.classList.remove('active'));
                tabPages.forEach(p => p.classList.remove('active'));

                item.classList.add('active');
                document.getElementById(`tab-${targetTab}`).classList.add('active');

                // Clear or start AI studio polling
                if (targetTab === 'analytics') {
                    startAiStudioPolling();
                } else {
                    stopAiStudioPolling();
                }

                // Titles
                switch (targetTab) {
                    case 'grid':
                        pageTitle.textContent = "Live Multi-Camera View";
                        pageSubtitle.textContent = "Real-time video streaming & live AI event monitoring";
                        break;
                    case 'cameras':
                        pageTitle.textContent = "Camera Device Configuration";
                        pageSubtitle.textContent = "Configure RTSP, MJPEG, and synthetic camera feeds";
                        break;
                    case 'analytics':
                        pageTitle.textContent = "AI & Image Processing Studio";
                        pageSubtitle.textContent = "Configure Motion, Object Detection, and Virtual Tripwire pipelines";
                        break;
                    case 'logs':
                        pageTitle.textContent = "Alert & Event Timeline";
                        pageSubtitle.textContent = "Review captured snapshot alerts and security triggers";
                        break;
                    case 'settings':
                        pageTitle.textContent = "System Preferences";
                        pageSubtitle.textContent = "Manage storage directories, themes, and retention policies";
                        break;
                }
            });
        });
    }

    // -----------------------------------------------------------------------
    // Data API Services
    // -----------------------------------------------------------------------
    async function loadCameras() {
        try {
            const res = await fetch('/api/cameras');
            cameras = await res.json();
        } catch (err) {
            console.error("Error loading cameras:", err);
        }
    }

    async function loadLayouts() {
        try {
            const res = await fetch('/api/layouts');
            layouts = await res.json();
        } catch (err) {
            console.error("Error loading layouts:", err);
        }
    }

    async function loadAiConfigs() {
        try {
            const res = await fetch('/api/analytics/configs');
            aiConfigs = await res.json();
        } catch (err) {
            console.error("Error loading AI configs:", err);
        }
    }

    async function loadEventLogs() {
        try {
            const res = await fetch('/api/analytics/events?limit=30');
            detectionEvents = await res.json();
            renderEventLogs();
        } catch (err) {
            console.error("Error loading event logs:", err);
        }
    }

    // -----------------------------------------------------------------------
    // Live Multi-Video Grid Rendering (HLS-aware)
    // -----------------------------------------------------------------------
    const hlsInstances = {}; // track hls.js instances per camera slot

    function isHlsStream(cam) {
        return cam.streamType === 3
            || (cam.url && cam.url.toLowerCase().endsWith('.m3u8'));
    }

    function renderGrid() {
        // Destroy existing hls.js instances before clearing
        Object.values(hlsInstances).forEach(h => { try { h.destroy(); } catch {} });
        Object.keys(hlsInstances).forEach(k => delete hlsInstances[k]);

        videoGrid.className = `video-grid-container grid-${currentLayout}`;
        videoGrid.innerHTML = '';

        const gridNavBar = document.getElementById('gridNavBar');
        const gridPageInfo = document.getElementById('gridPageInfo');
        const btnGridPrev = document.getElementById('btnGridPrev');
        const btnGridNext = document.getElementById('btnGridNext');
        const singleCamSelector = document.getElementById('singleCamSelector');
        const singleCamSelect = document.getElementById('singleCamSelect');

        if (!cameras || cameras.length === 0) {
            if (gridNavBar) gridNavBar.style.display = 'none';
            videoGrid.innerHTML = `
                <div class="card text-center py-5" style="grid-column: 1 / -1;">
                    <i class="fa-solid fa-video-slash fa-3x text-muted mb-3"></i>
                    <h4>No IP Cameras Registered</h4>
                    <p class="text-muted">Click "Add Camera" to configure video streams.</p>
                </div>`;
            return;
        }

        let visibleCams = [];

        if (currentLayout === '1x1') {
            // Single Camera View
            if (gridNavBar) gridNavBar.style.display = 'flex';
            if (singleCamSelector) singleCamSelector.style.display = 'flex';

            // Ensure valid singleCamSelectedId
            if (!singleCamSelectedId || !cameras.some(c => c.id === singleCamSelectedId)) {
                singleCamSelectedId = cameras[0].id;
            }

            const camIdx = cameras.findIndex(c => c.id === singleCamSelectedId);
            const currentCam = cameras[camIdx >= 0 ? camIdx : 0];
            visibleCams = [currentCam];

            // Populate single camera dropdown
            if (singleCamSelect) {
                singleCamSelect.innerHTML = cameras.map(c => 
                    `<option value="${c.id}" ${c.id === currentCam.id ? 'selected' : ''}>${c.name} (${c.group})</option>`
                ).join('');
            }

            if (gridPageInfo) {
                gridPageInfo.textContent = `Camera ${camIdx + 1} of ${cameras.length}: ${currentCam.name}`;
            }
            if (btnGridPrev) btnGridPrev.disabled = (camIdx <= 0);
            if (btnGridNext) btnGridNext.disabled = (camIdx >= cameras.length - 1);
        } else {
            // Multi-Camera Grid View (2x2, 3x3, 1+5)
            if (singleCamSelector) singleCamSelector.style.display = 'none';

            let capacity = 4;
            if (currentLayout === '3x3') capacity = 9;
            else if (currentLayout === '1+5') capacity = 6;
            else if (currentLayout === '2x2') capacity = 4;

            // Bounds check gridPageOffset
            if (gridPageOffset >= cameras.length) {
                gridPageOffset = Math.max(0, Math.floor((cameras.length - 1) / capacity) * capacity);
            }
            if (gridPageOffset < 0) gridPageOffset = 0;

            visibleCams = cameras.slice(gridPageOffset, gridPageOffset + capacity);

            const startNum = gridPageOffset + 1;
            const endNum = Math.min(cameras.length, gridPageOffset + capacity);

            if (gridNavBar) {
                gridNavBar.style.display = 'flex';
            }
            if (gridPageInfo) {
                gridPageInfo.textContent = `Cameras ${startNum}-${endNum} of ${cameras.length}`;
            }
            if (btnGridPrev) btnGridPrev.disabled = (gridPageOffset <= 0);
            if (btnGridNext) btnGridNext.disabled = (gridPageOffset + capacity >= cameras.length);
        }

        visibleCams.forEach((cam) => {
            const slot = document.createElement('div');
            slot.className = 'video-slot';
            const hls = isHlsStream(cam);
            const streamTypeBadge = hls ? 'HLS' : (cam.streamType === 2 ? 'RTSP' : 'LIVE');

            let mediaHtml;
            if (hls) {
                mediaHtml = `<video id="vid-stream-${cam.id}" autoplay muted playsinline
                    style="width:100%;height:100%;object-fit:cover;background:#000;"
                    onerror="this.onerror=null;"></video>`;
            } else {
                const mjpegUrl = `/api/streams/${cam.id}/mjpeg?t=${Date.now()}`;
                mediaHtml = `<img src="${mjpegUrl}" alt="${cam.name}" id="img-stream-${cam.id}"
                    style="width:100%;height:100%;object-fit:cover;"
                    onerror="this.onerror=null;this.src='https://placehold.co/640x360/0a0e17/00f2fe?text=Connecting...';">`;
            }

            slot.innerHTML = `
                <div class="video-header">
                    <span><i class="fa-solid fa-video"></i> ${cam.name}</span>
                    <div class="cam-status">
                        <i class="fa-solid fa-circle" style="color:#00ff99;font-size:8px;"></i>
                        ${cam.fps} FPS
                    </div>
                </div>
                <div class="video-feed-wrapper" id="feed-wrapper-${cam.id}">
                    <div class="video-osd">
                        <span class="osd-badge">${streamTypeBadge}</span>
                        <span class="osd-badge">${cam.group}</span>
                    </div>
                    ${mediaHtml}
                    <div class="video-controls-overlay">
                        <button class="btn-ctrl" title="Focus Single View (1x1)" onclick="focusCamera(${cam.id})"><i class="fa-solid fa-expand"></i></button>
                        <button class="btn-ctrl" title="Zoom In" onclick="zoomStream(${cam.id}, 1.25)"><i class="fa-solid fa-magnifying-glass-plus"></i></button>
                        <button class="btn-ctrl" title="Reset Zoom" onclick="zoomStream(${cam.id}, 1.0)"><i class="fa-solid fa-compress"></i></button>
                        <button class="btn-ctrl" title="Snapshot" onclick="captureSnapshot(${cam.id})"><i class="fa-solid fa-camera"></i></button>
                        <button class="btn-ctrl" title="AI Analytics" onclick="inspectCameraAi(${cam.id})"><i class="fa-solid fa-brain"></i></button>
                    </div>
                </div>`;
            videoGrid.appendChild(slot);

            // Attach hls.js to HLS video elements after DOM insert
            if (hls) {
                initHlsPlayer(cam.id, cam.url);
            }
        });
    }

    function initHlsPlayer(cameraId, hlsUrl) {
        const videoEl = document.getElementById(`vid-stream-${cameraId}`);
        if (!videoEl) return;

        if (typeof Hls === 'undefined') {
            // hls.js not loaded — try native HLS (Safari)
            if (videoEl.canPlayType('application/vnd.apple.mpegurl')) {
                videoEl.src = hlsUrl;
                videoEl.load();
            }
            return;
        }

        if (Hls.isSupported()) {
            const hls = new Hls({
                lowLatencyMode: true,
                backBufferLength: 30,
                maxBufferLength: 60
            });
            hls.loadSource(hlsUrl);
            hls.attachMedia(videoEl);
            hls.on(Hls.Events.MANIFEST_PARSED, () => videoEl.play().catch(() => {}));
            hls.on(Hls.Events.ERROR, (event, data) => {
                if (data.fatal) {
                    console.warn(`HLS fatal error for cam ${cameraId}:`, data.type);
                    hls.destroy();
                    delete hlsInstances[cameraId];
                    // Retry after 4s
                    setTimeout(() => initHlsPlayer(cameraId, hlsUrl), 4000);
                }
            });
            hlsInstances[cameraId] = hls;
        } else if (videoEl.canPlayType('application/vnd.apple.mpegurl')) {
            // Safari native HLS
            videoEl.src = hlsUrl;
            videoEl.load();
            videoEl.play().catch(() => {});
        } else {
            videoEl.parentElement.innerHTML += '<div class="osd-badge" style="position:absolute;top:50%;left:50%;transform:translate(-50%,-50%);">HLS not supported</div>';
        }
    }

    // -----------------------------------------------------------------------
    // Camera Configuration Setup Page
    // -----------------------------------------------------------------------
    function renderCameraSetupCards() {
        cameraCardsContainer.innerHTML = '';

        cameras.forEach(cam => {
            const card = document.createElement('div');
            card.className = 'card';
            card.innerHTML = `
                <div style="display: flex; justify-content: space-between; align-items: start; margin-bottom: 0.75rem;">
                    <div>
                        <h4 style="font-size: 1.1rem;"><i class="fa-solid fa-video"></i> ${cam.name}</h4>
                        <small style="color: var(--text-muted); font-family: var(--font-mono);">${cam.url}</small>
                    </div>
                    <span class="badge ${cam.isEnabled ? 'badge-online' : 'badge-offline'}">
                        ${cam.isEnabled ? 'ACTIVE' : 'DISABLED'}
                    </span>
                </div>
                <div style="font-size: 0.85rem; color: var(--text-secondary); margin-bottom: 1rem; line-height: 1.6;">
                    <div><strong>Stream Type:</strong> ${getStreamTypeName(cam.streamType)}</div>
                    <div><strong>Group:</strong> ${cam.group}</div>
                    <div><strong>Resolution:</strong> ${cam.width}x${cam.height} @ ${cam.fps} FPS</div>
                </div>
                <div style="display: flex; gap: 0.5rem; justify-content: flex-end;">
                    <button class="btn btn-outline" onclick="inspectCameraAi(${cam.id})"><i class="fa-solid fa-brain"></i> AI Setup</button>
                    <button class="btn btn-outline" onclick="editCamera(${cam.id})"><i class="fa-solid fa-pen"></i> Edit</button>
                    <button class="btn btn-danger" onclick="deleteCamera(${cam.id})"><i class="fa-solid fa-trash"></i></button>
                </div>
            `;
            cameraCardsContainer.appendChild(card);
        });
    }

    function getStreamTypeName(type) {
        switch (type) {
            case 0: return 'Synthetic Generator';
            case 1: return 'HTTP MJPEG';
            case 2: return 'RTSP Stream';
            case 3: return 'HLS Stream';
            default: return 'Custom Feed';
        }
    }

    // -----------------------------------------------------------------------
    // AI Video Analytics Studio (Smooth Camera Switching & Live Telemetry)
    // -----------------------------------------------------------------------
    function populateAiCameraDropdown(selectCameraId = null) {
        const select = document.getElementById('aiCameraSelect');
        select.innerHTML = '';
        
        if (!cameras || cameras.length === 0) {
            const opt = document.createElement('option');
            opt.textContent = "No cameras available";
            select.appendChild(opt);
            return;
        }

        cameras.forEach(c => {
            const opt = document.createElement('option');
            opt.value = c.id;
            opt.textContent = `${c.name} (${c.group})`;
            select.appendChild(opt);
        });

        const targetId = selectCameraId || (cameras.length > 0 ? cameras[0].id : 1);
        select.value = targetId;
        activeAiCameraId = targetId;
        loadAiConfigForSelectedCamera(targetId);
    }

    async function loadAiConfigForSelectedCamera(cameraId) {
        activeAiCameraId = cameraId;
        const previewWrapper = document.getElementById('aiPreviewWrapper');
        const previewImg = document.getElementById('aiPreviewImg');
        const previewVideo = document.getElementById('aiPreviewVideo');

        try {
            // Fetch stream info to know the type
            const infoRes = await fetch(`/api/streams/${cameraId}/info`);
            const info = infoRes.ok ? await infoRes.json() : null;
            const streamIsHls = info?.isHls || false;

            previewImg.style.opacity = '0.5';

            if (streamIsHls && previewVideo) {
                // Switch to video element for HLS preview
                previewImg.style.display = 'none';
                previewVideo.style.display = 'block';
                previewVideo.style.opacity = '0.5';
                // Reinit hls player in preview
                if (typeof Hls !== 'undefined' && Hls.isSupported()) {
                    if (window._aiPreviewHls) { window._aiPreviewHls.destroy(); }
                    const h = new Hls({ lowLatencyMode: true });
                    h.loadSource(info.hlsUrl);
                    h.attachMedia(previewVideo);
                    h.on(Hls.Events.MANIFEST_PARSED, () => {
                        previewVideo.play().catch(()=>{});
                        previewVideo.style.opacity = '1';
                    });
                    window._aiPreviewHls = h;
                } else {
                    previewVideo.src = info.hlsUrl;
                    previewVideo.load();
                    previewVideo.play().catch(()=>{});
                    previewVideo.style.opacity = '1';
                }
            } else {
                // MJPEG / RTSP / Synthetic: use <img>
                if (previewVideo) previewVideo.style.display = 'none';
                previewImg.style.display = 'block';
                setTimeout(() => {
                    previewImg.src = `/api/streams/${cameraId}/mjpeg?t=${Date.now()}`;
                    previewImg.style.opacity = '1';
                }, 50);
            }

            // Fetch AI config
            const res = await fetch(`/api/analytics/configs/${cameraId}`);
            const config = await res.json();

            // Populate form fields
            document.getElementById('aiMotionToggle').checked = config.enableMotionDetection;
            document.getElementById('motionSensSlider').value = config.motionSensitivity || 30;
            document.getElementById('motionSensVal').textContent = `${config.motionSensitivity || 30}%`;
            document.getElementById('aiObjectToggle').checked = config.enableObjectDetection;
            document.getElementById('aiTripwireToggle').checked = config.enableTripwire;

            // Target objects checkboxes
            const targets = (config.targetObjects || 'Person,Vehicle').split(',');
            document.querySelectorAll('.aiTargetCheck').forEach(chk => {
                chk.checked = targets.includes(chk.value);
            });

            // Update live telemetry immediately
            updateLiveAiTelemetry();
        } catch (err) {
            console.error("Error loading AI config for camera:", err);
        }
    }

    function startAiStudioPolling() {
        stopAiStudioPolling();
        updateLiveAiTelemetry();
        aiTelemetryTimer = setInterval(updateLiveAiTelemetry, 800);
    }

    function stopAiStudioPolling() {
        if (aiTelemetryTimer) {
            clearInterval(aiTelemetryTimer);
            aiTelemetryTimer = null;
        }
    }

    async function updateLiveAiTelemetry() {
        if (!activeAiCameraId) return;
        try {
            const res = await fetch(`/api/analytics/live/${activeAiCameraId}`);
            if (!res.ok) return;
            const data = await res.json();

            document.getElementById('teleMotion').textContent = `${data.motionLevel.toFixed(1)}%`;
            document.getElementById('teleObjects').textContent = data.detectedObjectsCount;
            document.getElementById('teleCrossings').textContent = data.tripwireTotalCount;
        } catch (e) {}
    }

    // -----------------------------------------------------------------------
    // Event Logs Table
    // -----------------------------------------------------------------------
    function renderEventLogs() {
        logsTableBody.innerHTML = '';
        navAlertCount.textContent = detectionEvents.length;

        if (detectionEvents.length === 0) {
            logsTableBody.innerHTML = `<tr><td colspan="6" class="text-center text-muted py-4">No alert events triggered yet.</td></tr>`;
            return;
        }

        detectionEvents.forEach(evt => {
            const tr = document.createElement('tr');
            const dateStr = new Date(evt.timestamp).toLocaleTimeString();
            let badgeClass = evt.eventType === 'TripwireCrossed' ? 'badge-danger' : 'badge-warning';

            tr.innerHTML = `
                <td style="font-family: var(--font-mono);">${dateStr}</td>
                <td><strong>${evt.cameraName}</strong></td>
                <td><span class="badge ${badgeClass}">${evt.eventType}</span></td>
                <td>${evt.details || 'Detection Alert'}</td>
                <td style="font-family: var(--font-mono);">${(evt.confidence * 100).toFixed(0)}%</td>
                <td>
                    ${evt.snapshotPath ? `<button class="btn btn-outline" style="padding: 2px 8px; font-size: 0.75rem;" onclick="viewSnapshot('${evt.snapshotPath}', '${evt.cameraName} - ${evt.eventType}')"><i class="fa-solid fa-image"></i> View</button>` : '-'}
                </td>
            `;
            logsTableBody.appendChild(tr);
        });
    }

    // -----------------------------------------------------------------------
    // SignalR Hub & Live Alerts
    // -----------------------------------------------------------------------
    function initSignalR() {
        if (typeof signalR === 'undefined') return;

        hubConnection = new signalR.HubConnectionBuilder()
            .withUrl('/hubs/camera')
            .withAutomaticReconnect()
            .build();

        hubConnection.on('ReceiveAlertEvent', (alertEvent) => {
            detectionEvents.unshift(alertEvent);
            if (detectionEvents.length > 50) detectionEvents.pop();
            renderEventLogs();

            // Flash visual indicator on camera frame wrapper
            const feed = document.getElementById(`feed-wrapper-${alertEvent.cameraId}`);
            if (feed) {
                feed.style.outline = "3px solid #ff0055";
                setTimeout(() => feed.style.outline = "none", 2000);
            }
        });

        hubConnection.start().catch(err => console.error("SignalR Connection Error:", err));
    }

    // -----------------------------------------------------------------------
    // System Telemetry Polling
    // -----------------------------------------------------------------------
    function startTelemetryPolling() {
        setInterval(async () => {
            try {
                const res = await fetch('/api/analytics/metrics');
                const metrics = await res.json();

                document.getElementById('cpuFill').style.width = `${metrics.cpuUsagePercent}%`;
                document.getElementById('cpuVal').textContent = `${metrics.cpuUsagePercent}%`;

                document.getElementById('ramFill').style.width = `${Math.min(100, (metrics.memoryUsedMb / 1024) * 100)}%`;
                document.getElementById('ramVal').textContent = `${metrics.memoryUsedMb} MB`;

                document.getElementById('streamCountVal').textContent = `${metrics.activeStreamsCount} Active`;
            } catch (e) {}
        }, 3000);
    }

    // -----------------------------------------------------------------------
    // Global UI Event Listeners
    // -----------------------------------------------------------------------
    function setupEvents() {
        // Layout Preset Selector
        layoutPresetSelect.addEventListener('change', (e) => {
            currentLayout = e.target.value;
            gridPageOffset = 0;
            renderGrid();
        });

        // Grid Navigation & Pagination
        const btnPrev = document.getElementById('btnGridPrev');
        if (btnPrev) {
            btnPrev.addEventListener('click', () => {
                if (currentLayout === '1x1') {
                    const idx = cameras.findIndex(c => c.id === singleCamSelectedId);
                    if (idx > 0) {
                        singleCamSelectedId = cameras[idx - 1].id;
                        renderGrid();
                    }
                } else {
                    let capacity = 4;
                    if (currentLayout === '3x3') capacity = 9;
                    else if (currentLayout === '1+5') capacity = 6;
                    gridPageOffset = Math.max(0, gridPageOffset - capacity);
                    renderGrid();
                }
            });
        }

        const btnNext = document.getElementById('btnGridNext');
        if (btnNext) {
            btnNext.addEventListener('click', () => {
                if (currentLayout === '1x1') {
                    const idx = cameras.findIndex(c => c.id === singleCamSelectedId);
                    if (idx < cameras.length - 1) {
                        singleCamSelectedId = cameras[idx + 1].id;
                        renderGrid();
                    }
                } else {
                    let capacity = 4;
                    if (currentLayout === '3x3') capacity = 9;
                    else if (currentLayout === '1+5') capacity = 6;
                    if (gridPageOffset + capacity < cameras.length) {
                        gridPageOffset += capacity;
                        renderGrid();
                    }
                }
            });
        }

        const singleSelect = document.getElementById('singleCamSelect');
        if (singleSelect) {
            singleSelect.addEventListener('change', (e) => {
                singleCamSelectedId = parseInt(e.target.value);
                renderGrid();
            });
        }

        // Add Camera Modal
        document.getElementById('btnQuickAddCam').addEventListener('click', openAddCamModal);
        document.getElementById('btnOpenAddCamModal').addEventListener('click', openAddCamModal);
        document.getElementById('btnCloseCamModal').addEventListener('click', closeCamModal);
        document.getElementById('btnCancelCamModal').addEventListener('click', closeCamModal);

        // Snapshot Modal Close
        document.getElementById('btnCloseSnapshotModal').addEventListener('click', () => {
            snapshotModal.classList.remove('active');
        });

        // Camera Form Submit
        cameraForm.addEventListener('submit', async (e) => {
            e.preventDefault();
            const id = parseInt(document.getElementById('camId').value);
            const camData = {
                id: id,
                name: document.getElementById('camName').value,
                streamType: parseInt(document.getElementById('camStreamType').value),
                url: document.getElementById('camUrl').value,
                username: document.getElementById('camUser').value || null,
                password: document.getElementById('camPass').value || null,
                fps: parseInt(document.getElementById('camFps').value) || 15,
                group: document.getElementById('camGroup').value || 'General',
                isEnabled: true
            };

            let createdCam = null;
            if (id === 0) {
                const res = await fetch('/api/cameras', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(camData)
                });
                createdCam = await res.json();
            } else {
                await fetch(`/api/cameras/${id}`, {
                    method: 'PUT',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(camData)
                });
            }

            closeCamModal();
            await loadCameras();
            renderGrid();
            renderCameraSetupCards();
            populateAiCameraDropdown(createdCam ? createdCam.id : id);
        });

        // AI Sensitivity Slider
        const slider = document.getElementById('motionSensSlider');
        slider.addEventListener('input', (e) => {
            document.getElementById('motionSensVal').textContent = `${e.target.value}%`;
        });

        // AI Stream Selector Dropdown Change Handler
        document.getElementById('aiCameraSelect').addEventListener('change', (e) => {
            const selectedId = parseInt(e.target.value);
            loadAiConfigForSelectedCamera(selectedId);
        });

        // Apply AI Config Button
        document.getElementById('btnSaveAiSettings').addEventListener('click', async () => {
            const cameraId = parseInt(document.getElementById('aiCameraSelect').value);
            const targetChecks = Array.from(document.querySelectorAll('.aiTargetCheck:checked')).map(c => c.value).join(',');

            const aiData = {
                cameraId: cameraId,
                enableMotionDetection: document.getElementById('aiMotionToggle').checked,
                motionSensitivity: parseFloat(document.getElementById('motionSensSlider').value),
                enableObjectDetection: document.getElementById('aiObjectToggle').checked,
                targetObjects: targetChecks,
                enableTripwire: document.getElementById('aiTripwireToggle').checked
            };

            const res = await fetch(`/api/analytics/configs/${cameraId}`, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(aiData)
            });

            if (res.ok) {
                // Refresh preview stream immediately
                loadAiConfigForSelectedCamera(cameraId);
                
                const btn = document.getElementById('btnSaveAiSettings');
                const origHtml = btn.innerHTML;
                btn.innerHTML = '<i class="fa-solid fa-check"></i> Applied Successfully!';
                setTimeout(() => btn.innerHTML = origHtml, 2000);
            }
        });
    }

    // Modal Helpers
    function openAddCamModal() {
        document.getElementById('modalCamTitle').innerHTML = '<i class="fa-solid fa-video"></i> Add New Camera';
        document.getElementById('camId').value = "0";
        cameraForm.reset();
        document.getElementById('camFps').value = "15";
        document.getElementById('camGroup').value = "General";
        cameraModal.classList.add('active');
    }

    function closeCamModal() {
        cameraModal.classList.remove('active');
    }

    // Window Exposure for inline buttons
    window.editCamera = async (id) => {
        const cam = cameras.find(c => c.id === id);
        if (!cam) return;

        document.getElementById('modalCamTitle').innerHTML = '<i class="fa-solid fa-pen"></i> Edit Camera';
        document.getElementById('camId').value = cam.id;
        document.getElementById('camName').value = cam.name;
        document.getElementById('camStreamType').value = cam.streamType;
        document.getElementById('camUrl').value = cam.url;
        document.getElementById('camUser').value = cam.username || '';
        document.getElementById('camPass').value = cam.password || '';
        document.getElementById('camFps').value = cam.fps;
        document.getElementById('camGroup').value = cam.group;

        cameraModal.classList.add('active');
    };

    window.deleteCamera = async (id) => {
        if (confirm('Are you sure you want to delete this camera?')) {
            await fetch(`/api/cameras/${id}`, { method: 'DELETE' });
            await loadCameras();
            renderGrid();
            renderCameraSetupCards();
            populateAiCameraDropdown();
        }
    };

    window.zoomStream = (id, scale) => {
        const img = document.getElementById(`img-stream-${id}`);
        if (img) img.style.transform = `scale(${scale})`;
    };

    window.focusCamera = (id) => {
        currentLayout = '1x1';
        layoutPresetSelect.value = '1x1';
        singleCamSelectedId = id;
        renderGrid();
    };

    window.captureSnapshot = (id) => {
        window.open(`/api/streams/${id}/snapshot`, '_blank');
    };

    window.inspectCameraAi = (id) => {
        const tabItem = document.querySelector('.nav-item[data-tab="analytics"]');
        if (tabItem) tabItem.click();
        const select = document.getElementById('aiCameraSelect');
        select.value = id;
        loadAiConfigForSelectedCamera(id);
    };

    window.viewSnapshot = (url, details) => {
        document.getElementById('modalSnapshotImg').src = url;
        document.getElementById('modalSnapshotDetails').textContent = details;
        snapshotModal.classList.add('active');
    };

    // Run Initialization
    init();
});
