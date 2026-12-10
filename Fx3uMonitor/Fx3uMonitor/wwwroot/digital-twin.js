(() => {
  const container = document.getElementById("viewport");
  const modeBadge = document.getElementById("modeBadge");
  const statusTitle = document.getElementById("statusTitle");
  const statusSub = document.getElementById("statusSub");
  const simControls = document.getElementById("simControls");
  const btnModeLive = document.getElementById("btnModeLive");
  const btnModeSim = document.getElementById("btnModeSim");
  const btnSimEms = document.getElementById("btnSimEms");
  const btnSimTune = document.getElementById("btnSimTune");

  // --- Three.js 場景初始化（夏天藍天白雲風格）---
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0xd2efff);
  scene.fog = new THREE.Fog(0xd2efff, 18, 45);

  const camera = new THREE.PerspectiveCamera(45, window.innerWidth / window.innerHeight, 0.1, 100);
  const renderer = new THREE.WebGLRenderer({ antialias: true });
  renderer.setSize(window.innerWidth, window.innerHeight);
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  container.appendChild(renderer.domElement);

  // 燈光
  const hemiLight = new THREE.HemisphereLight(0xffffff, 0x93c5fd, 0.9);
  hemiLight.position.set(0, 12, 0);
  scene.add(hemiLight);

  const dirLight = new THREE.DirectionalLight(0xfffbeb, 1.15);
  dirLight.position.set(6, 11, 7);
  dirLight.castShadow = true;
  dirLight.shadow.mapSize.set(1024, 1024);
  scene.add(dirLight);

  // 地板網格
  const floor = new THREE.Mesh(
    new THREE.PlaneGeometry(40, 40),
    new THREE.MeshStandardMaterial({ color: 0xe6f4fe, roughness: 0.9 })
  );
  floor.rotation.x = -Math.PI / 2;
  floor.position.y = -0.02;
  floor.receiveShadow = true;
  scene.add(floor);

  const grid = new THREE.GridHelper(24, 24, 0x7dd3fc, 0xbae6fd);
  scene.add(grid);

  // --- 簡易滑鼠軌道攝影機 ---
  const camState = {
    theta: 0.65,
    phi: 0.92,
    radius: 10.5,
    target: new THREE.Vector3(0, 1.3, 0),
    dragging: false,
    panning: false,
    lastX: 0,
    lastY: 0
  };

  function updateCamera() {
    const sinPhi = Math.sin(camState.phi);
    camera.position.x = camState.target.x + camState.radius * sinPhi * Math.sin(camState.theta);
    camera.position.y = camState.target.y + camState.radius * Math.cos(camState.phi);
    camera.position.z = camState.target.z + camState.radius * sinPhi * Math.cos(camState.theta);
    camera.lookAt(camState.target);
  }
  updateCamera();

  window.resetCamera = () => {
    camState.theta = 0.65;
    camState.phi = 0.92;
    camState.radius = 10.5;
    camState.target.set(0, 1.3, 0);
    updateCamera();
  };

  const dom = renderer.domElement;
  dom.addEventListener("contextmenu", (e) => e.preventDefault());
  dom.addEventListener("mousedown", (e) => {
    camState.lastX = e.clientX;
    camState.lastY = e.clientY;
    if (e.button === 0) camState.dragging = true;
    if (e.button === 2) camState.panning = true;
  });
  window.addEventListener("mouseup", () => {
    camState.dragging = false;
    camState.panning = false;
  });
  window.addEventListener("mousemove", (e) => {
    const dx = e.clientX - camState.lastX;
    const dy = e.clientY - camState.lastY;
    camState.lastX = e.clientX;
    camState.lastY = e.clientY;
    if (camState.dragging) {
      camState.theta -= dx * 0.008;
      camState.phi = Math.max(0.2, Math.min(1.48, camState.phi - dy * 0.008));
      updateCamera();
    } else if (camState.panning) {
      camState.target.x -= dx * 0.01;
      camState.target.y += dy * 0.01;
      updateCamera();
    }
  });
  dom.addEventListener("wheel", (e) => {
    camState.radius = Math.max(4.5, Math.min(20, camState.radius + e.deltaY * 0.006));
    updateCamera();
  });
  dom.addEventListener("dblclick", window.resetCamera);

  // --- 機電整合丙級第三題 3D 機構建模 ---
  const aluminumMat = new THREE.MeshStandardMaterial({ color: 0xcbd5e1, metalness: 0.45, roughness: 0.35 });
  const darkMetalMat = new THREE.MeshStandardMaterial({ color: 0x334155, metalness: 0.5, roughness: 0.4 });
  const blueAnodizedMat = new THREE.MeshStandardMaterial({ color: 0x0284c7, metalness: 0.4, roughness: 0.35 });

  // 底座平台
  const basePlate = new THREE.Mesh(new THREE.BoxGeometry(6.8, 0.25, 4.4), aluminumMat);
  basePlate.position.set(0, 0.125, 0);
  basePlate.castShadow = true;
  basePlate.receiveShadow = true;
  scene.add(basePlate);

  // 料倉（Magazine）
  const magazine = new THREE.Mesh(new THREE.BoxGeometry(0.95, 1.5, 0.95), new THREE.MeshStandardMaterial({
    color: 0x94a3b8, transparent: true, opacity: 0.55
  }));
  magazine.position.set(-2.3, 1.0, 0);
  scene.add(magazine);

  // 推料缸 A (Pusher)
  const pusherBody = new THREE.Mesh(new THREE.BoxGeometry(1.1, 0.45, 0.5), darkMetalMat);
  pusherBody.position.set(-3.0, 0.48, 0);
  scene.add(pusherBody);

  const pusherRodGroup = new THREE.Group();
  const rod = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.08, 1.4, 16), aluminumMat);
  rod.rotation.z = Math.PI / 2;
  rod.position.set(0.55, 0, 0);
  const pusherHead = new THREE.Mesh(new THREE.BoxGeometry(0.18, 0.36, 0.52), blueAnodizedMat);
  pusherHead.position.set(1.25, 0, 0);
  pusherRodGroup.add(rod, pusherHead);
  pusherRodGroup.position.set(-2.7, 0.48, 0);
  scene.add(pusherRodGroup);

  // 前端定位治具與方向感測器 s1 (X10)
  const fixture = new THREE.Mesh(new THREE.BoxGeometry(0.9, 0.14, 0.9), darkMetalMat);
  fixture.position.set(0, 0.32, 0);
  scene.add(fixture);

  const sensorBody = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.35, 0.22), darkMetalMat);
  sensorBody.position.set(0, 0.48, 0.72);
  scene.add(sensorBody);

  const sensorLedMat = new THREE.MeshStandardMaterial({ color: 0x38bdf8, emissive: 0x0284c7, emissiveIntensity: 0.4 });
  const sensorLed = new THREE.Mesh(new THREE.SphereGeometry(0.08, 16, 16), sensorLedMat);
  sensorLed.position.set(0, 0.7, 0.72);
  scene.add(sensorLed);

  // 出料斜坡（0° 排料）
  const chute = new THREE.Mesh(new THREE.BoxGeometry(2.2, 0.12, 0.95), aluminumMat);
  chute.position.set(1.7, 0.35, 0);
  chute.rotation.z = -0.14;
  chute.receiveShadow = true;
  scene.add(chute);

  // 龍門支架（支撐迴轉缸與升降模組）
  const pillarL = new THREE.Mesh(new THREE.BoxGeometry(0.22, 2.7, 0.22), aluminumMat);
  pillarL.position.set(0, 1.6, -1.35);
  const topArm = new THREE.Mesh(new THREE.BoxGeometry(0.32, 0.22, 1.7), aluminumMat);
  topArm.position.set(0, 2.88, -0.6);
  scene.add(pillarL, topArm);

  // 迴轉缸 B + 升降模組 D + 真空吸盤 C
  const rotaryGroup = new THREE.Group();
  rotaryGroup.position.set(0, 2.7, 0);
  scene.add(rotaryGroup);

  const rotaryDrum = new THREE.Mesh(new THREE.CylinderGeometry(0.32, 0.32, 0.35, 24), blueAnodizedMat);
  rotaryGroup.add(rotaryDrum);

  const liftGroup = new THREE.Group();
  liftGroup.position.set(0, -0.4, 0);
  rotaryGroup.add(liftGroup);

  const liftShaft = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.09, 1.3, 16), aluminumMat);
  liftShaft.position.set(0, -0.45, 0);
  const suctionCup = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.24, 0.16, 20), darkMetalMat);
  suctionCup.position.set(0, -1.14, 0);

  const vacuumRingMat = new THREE.MeshStandardMaterial({
    color: 0x22d3ee, emissive: 0x06b6d4, emissiveIntensity: 0.0, transparent: true, opacity: 0.85
  });
  const vacuumRing = new THREE.Mesh(new THREE.TorusGeometry(0.22, 0.035, 10, 24), vacuumRingMat);
  vacuumRing.rotation.x = Math.PI / 2;
  vacuumRing.position.set(0, -1.21, 0);

  liftGroup.add(liftShaft, suctionCup, vacuumRing);

  // 方形工件（含明顯凹槽）
  function createWorkpiece() {
    const g = new THREE.Group();
    const bodyMat = new THREE.MeshStandardMaterial({ color: 0xf59e0b, roughness: 0.35, metalness: 0.15 });
    const grooveMat = new THREE.MeshStandardMaterial({ color: 0x78350f, roughness: 0.6 });
    const mainBox = new THREE.Mesh(new THREE.BoxGeometry(0.62, 0.34, 0.62), bodyMat);
    mainBox.castShadow = true;
    // 凹槽標記條（代表凹槽開口邊）
    const grooveBar = new THREE.Mesh(new THREE.BoxGeometry(0.64, 0.16, 0.16), grooveMat);
    grooveBar.position.set(0, 0.11, -0.24);
    g.add(mainBox, grooveBar);
    return g;
  }

  const workpiece = createWorkpiece();
  workpiece.position.set(-2.3, 0.56, 0);
  scene.add(workpiece);

  // 三色訊號塔燈 (RL Y15, YL Y16, GL Y17)
  const towerPole = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 1.2, 12), darkMetalMat);
  towerPole.position.set(2.8, 0.85, -1.5);
  scene.add(towerPole);

  function createTowerLamp(yOffset, baseHex) {
    const mat = new THREE.MeshStandardMaterial({
      color: baseHex, emissive: baseHex, emissiveIntensity: 0.08, roughness: 0.25
    });
    const mesh = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.14, 0.24, 18), mat);
    mesh.position.set(2.8, yOffset, -1.5);
    scene.add(mesh);
    return mat;
  }
  const greenLampMat = createTowerLamp(1.55, 0x22c55e);
  const yellowLampMat = createTowerLamp(1.81, 0xfacc15);
  const redLampMat = createTowerLamp(2.07, 0xef4444);

  // --- 狀態與動畫目標值 ---
  let twinMode = "sim"; // 'live' | 'sim'
  const animTarget = {
    pusherX: -2.7,       // -2.7 (後端) .. -1.45 (前端)
    rotaryAngle: 0,      // 0, +PI/2, -PI/2
    liftY: -0.4,         // -0.4 (上位) .. -0.98 (下位)
    vacuumOn: false,
    redOn: false,
    yellowOn: false,
    greenOn: true,
    sensorLeft: false,
    ems: false,
    workpieceAttached: false,
    workpiecePos: new THREE.Vector3(-2.3, 0.56, 0),
    workpieceRotY: 0,
    chuteSlideT: -1
  };

  // --- 純模擬狀態機 ---
  const simState = {
    running: false,
    ems: false,
    completed: 0,
    queue: [],
    timer: 0,
    currentAction: null,
    grooveSide: "left", // 'left' (+90) | 'right' (-90)
    continuousRemaining: 0,
    tuneSteps: [],
    tuneIndex: 0
  };

  window.setTwinMode = (mode) => {
    twinMode = mode;
    btnModeLive.classList.toggle("active-mode", mode === "live");
    btnModeSim.classList.toggle("active-mode", mode === "sim");
    simControls.classList.toggle("hidden", mode === "live");
    if (mode === "sim") {
      modeBadge.className = "badge badge-sim";
      modeBadge.textContent = "純模擬模式 (Standalone)";
    } else {
      modeBadge.className = "badge badge-live";
      modeBadge.textContent = "虛實同動模式 (PLC)";
      statusTitle.textContent = "等待 PLC 資料同步...";
    }
  };

  function enqueueCycle(side) {
    simState.grooveSide = side;
    const pickAngle = side === "left" ? Math.PI / 2 : -Math.PI / 2;
    const grooveInitRot = side === "left" ? -Math.PI / 2 : Math.PI / 2;

    simState.queue.push(
      { dur: 0.65, label: "1. 推料缸推出定位 (a1)", run: () => {
        animTarget.redOn = true; animTarget.greenOn = false;
        animTarget.pusherX = -1.45;
        animTarget.workpieceAttached = false;
        animTarget.workpiecePos.set(0, 0.56, 0);
        animTarget.workpieceRotY = grooveInitRot;
      }},
      { dur: 0.55, label: `2. s1 判別方向 (${side === "left" ? "左側" : "右側"})`, run: () => {
        animTarget.sensorLeft = side === "left";
      }},
      { dur: 0.65, label: `3. 迴轉至 ${side === "left" ? "+90°" : "-90°"}`, run: () => {
        animTarget.rotaryAngle = pickAngle;
      }},
      { dur: 0.55, label: "4. 升降下降並真空吸取", run: () => {
        animTarget.liftY = -0.98;
        animTarget.vacuumOn = true;
      }},
      { dur: 0.55, label: "5. 升降上升至上位", run: () => {
        animTarget.workpieceAttached = true;
        animTarget.liftY = -0.4;
      }},
      { dur: 0.70, label: "6. 迴轉至 0° 排料位置 (Y3+Y4)", run: () => {
        animTarget.rotaryAngle = 0;
      }},
      { dur: 0.65, label: "7. 放料排料並退回原點", run: () => {
        animTarget.vacuumOn = false;
        animTarget.workpieceAttached = false;
        animTarget.chuteSlideT = 0;
        animTarget.pusherX = -2.7;
      }},
      { dur: 0.45, label: "8. 完成循環回待機", run: () => {
        simState.completed++;
        if (simState.continuousRemaining > 1) {
          simState.continuousRemaining--;
          enqueueCycle(Math.random() > 0.5 ? "left" : "right");
        } else {
          simState.continuousRemaining = 0;
          animTarget.redOn = false;
          animTarget.greenOn = true;
          animTarget.workpiecePos.set(-2.3, 0.56, 0);
          animTarget.chuteSlideT = -1;
        }
      }}
    );
  }

  window.simRunSingle = (side) => {
    if (simState.ems) return;
    simState.queue = [];
    simState.currentAction = null;
    simState.continuousRemaining = 0;
    enqueueCycle(side);
  };

  window.simRunContinuous = () => {
    if (simState.ems) return;
    simState.queue = [];
    simState.currentAction = null;
    simState.continuousRemaining = 4;
    enqueueCycle("left");
  };

  window.simRunStepTune = () => {
    if (simState.ems) return;
    if (simState.tuneSteps.length === 0) {
      simState.queue = [];
      simState.currentAction = null;
      simState.continuousRemaining = 0;
      simState.tuneIndex = 0;
      simState.tuneSteps = [
        { dur: 0.65, label: "調機 #1：推料缸推出定位 (a1)", run: () => {
          animTarget.redOn = true; animTarget.greenOn = false;
          animTarget.pusherX = -1.45;
          animTarget.workpieceAttached = false;
          animTarget.workpiecePos.set(0, 0.56, 0);
          animTarget.workpieceRotY = -Math.PI / 2;
        }},
        { dur: 0.65, label: "調機 #2：s1 判別左側凹槽 → 迴轉 +90°", run: () => {
          animTarget.sensorLeft = true;
          animTarget.rotaryAngle = Math.PI / 2;
        }},
        { dur: 0.65, label: "調機 #3：升降下降並真空吸取", run: () => {
          animTarget.liftY = -0.98;
          animTarget.vacuumOn = true;
        }},
        { dur: 0.70, label: "調機 #4：升降上升並轉至 0° 排料 (Y3+Y4)", run: () => {
          animTarget.workpieceAttached = true;
          animTarget.liftY = -0.4;
          animTarget.rotaryAngle = 0;
        }},
        { dur: 0.70, label: "調機 #5：放料排料並退回原點 (調機完成)", run: () => {
          animTarget.vacuumOn = false;
          animTarget.workpieceAttached = false;
          animTarget.chuteSlideT = 0;
          animTarget.pusherX = -2.7;
          animTarget.redOn = false;
          animTarget.greenOn = true;
          simState.completed++;
        }}
      ];
    }

    if (simState.tuneIndex < simState.tuneSteps.length) {
      const step = simState.tuneSteps[simState.tuneIndex++];
      simState.queue.push(step);
      btnSimTune.textContent = simState.tuneIndex >= simState.tuneSteps.length
        ? "模擬指定 (# 下一步)"
        : `下一步 (#${simState.tuneIndex + 1}/5)`;
      if (simState.tuneIndex >= simState.tuneSteps.length) {
        simState.tuneSteps = [];
        simState.tuneIndex = 0;
      }
    }
  };

  window.simRunHoming = () => {
    if (simState.ems) return;
    simState.queue = [];
    simState.currentAction = null;
    simState.continuousRemaining = 0;
    animTarget.vacuumOn = false;
    animTarget.workpieceAttached = false;
    animTarget.liftY = -0.4;
    animTarget.rotaryAngle = 0;
    animTarget.pusherX = -2.7;
    animTarget.redOn = false;
    animTarget.yellowOn = true;
    animTarget.greenOn = false;
    statusTitle.textContent = "復歸模式 — 原點復歸完成";
    setTimeout(() => {
      if (twinMode === "sim" && !simState.ems) {
        animTarget.yellowOn = false;
        animTarget.greenOn = true;
        statusTitle.textContent = "待機 / 機械原點";
      }
    }, 1200);
  };

  window.simToggleEms = () => {
    simState.ems = !simState.ems;
    animTarget.ems = simState.ems;
    btnSimEms.textContent = simState.ems ? "解除 EMS" : "急停 EMS";
    if (simState.ems) {
      simState.queue = [];
      simState.currentAction = null;
      modeBadge.className = "badge badge-ems";
      modeBadge.textContent = "緊急停止 (EMS 觸發)";
      statusTitle.textContent = "急停鎖定中（吸盤保持狀態）";
    } else {
      modeBadge.className = "badge badge-sim";
      modeBadge.textContent = "純模擬模式 (Standalone)";
      statusTitle.textContent = "EMS 已解除，請執行原點復歸";
    }
  };

  window.simJog = (cmd) => {
    if (simState.ems) return;
    if (cmd === "pusher") animTarget.pusherX = animTarget.pusherX < -2.0 ? -1.45 : -2.7;
    if (cmd === "rotPlus") animTarget.rotaryAngle = Math.PI / 2;
    if (cmd === "rotZero") animTarget.rotaryAngle = 0;
    if (cmd === "rotMinus") animTarget.rotaryAngle = -Math.PI / 2;
    if (cmd === "lift") animTarget.liftY = animTarget.liftY > -0.7 ? -0.98 : -0.4;
    if (cmd === "vacuum") {
      animTarget.vacuumOn = !animTarget.vacuumOn;
      animTarget.workpieceAttached = animTarget.vacuumOn;
    }
  };

  // --- 接收來自 C# WinForms 的即時 PLC 狀態（虛實同動）---
  function applyPlcPayload(data) {
    if (twinMode !== "live") return;

    if (!data.connected) {
      modeBadge.className = "badge badge-live";
      modeBadge.textContent = "虛實同動 — 未連線";
      statusTitle.textContent = "尚未連線至 FX3U PLC";
      return;
    }

    const x = data.x || [];
    const y = data.y || [];
    animTarget.ems = !!data.isEmergencyStopped;

    if (animTarget.ems) {
      modeBadge.className = "badge badge-ems";
      modeBadge.textContent = "緊急停止 (X17 EMS=OFF)";
    } else {
      modeBadge.className = "badge badge-live";
      modeBadge.textContent = "虛實同動 (PLC 即時連線)";
    }

    statusTitle.textContent = data.stepDescription || data.modeText || "運轉中";

    // 推料缸 (X0 前 / X1 後 / Y0 伸出)
    animTarget.pusherX = (x[0] || y[0]) ? -1.45 : -2.7;

    // 迴轉缸 (X2=0°, X3=+90°, X4=-90°)
    if (x[3]) animTarget.rotaryAngle = Math.PI / 2;
    else if (x[4]) animTarget.rotaryAngle = -Math.PI / 2;
    else if (x[2] || (y[3] && y[4])) animTarget.rotaryAngle = 0;

    // 升降模組 (X6 上 / X7 下)
    animTarget.liftY = x[7] ? -0.98 : -0.4;

    // 真空吸盤 (X5 壓力 / Y5 吸)
    animTarget.vacuumOn = !!(x[5] || y[5]);
    animTarget.workpieceAttached = !!x[5];
    if (x[0] && !x[5]) {
      animTarget.workpiecePos.set(0, 0.56, 0);
      animTarget.chuteSlideT = -1;
    } else if (x[2] && y[6] && !x[5]) {
      animTarget.chuteSlideT = 0;
    }

    // 方向與燈號
    animTarget.sensorLeft = !!x[8];
    animTarget.redOn = !!y[13];
    animTarget.yellowOn = !!y[14];
    animTarget.greenOn = !!y[15];

    statusSub.innerHTML =
      `模式: ${data.modeText || "--"}<br/>` +
      `方向鎖存: ${data.latchedDirection || "待判別"} | 累計完成: ${data.totalCompletedCount ?? 0}`;
  }

  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener("message", (event) => {
      const msg = typeof event.data === "string" ? JSON.parse(event.data) : event.data;
      if (msg && msg.type === "plcState") {
        applyPlcPayload(msg);
      } else if (msg && msg.type === "setMode") {
        window.setTwinMode(msg.mode);
      }
    });
  }

  // --- 主渲染與物理插值迴圈 ---
  let prevTime = performance.now();
  function animate(now) {
    requestAnimationFrame(animate);
    const dt = Math.min((now - prevTime) / 1000, 0.05);
    prevTime = now;

    // 模擬佇列推進
    if (twinMode === "sim" && !simState.ems) {
      if (!simState.currentAction && simState.queue.length > 0) {
        simState.currentAction = simState.queue.shift();
        simState.timer = 0;
        simState.currentAction.run();
        statusTitle.textContent = simState.currentAction.label;
      }
      if (simState.currentAction) {
        simState.timer += dt;
        if (simState.timer >= simState.currentAction.dur) {
          simState.currentAction = null;
        }
      }
      const rotDeg = Math.round((animTarget.rotaryAngle * 180) / Math.PI);
      statusSub.innerHTML =
        `推料: ${animTarget.pusherX > -2 ? "前端" : "後端"} | 迴轉: ${rotDeg}° | 升降: ${animTarget.liftY < -0.7 ? "下位" : "上位"}<br/>` +
        `吸盤: ${animTarget.vacuumOn ? "吸附" : "釋放"} | 完成件數: ${simState.completed}`;
    }

    // 平滑插值機構位置
    const lerpSpeed = Math.min(1, dt * 10);
    pusherRodGroup.position.x += (animTarget.pusherX - pusherRodGroup.position.x) * lerpSpeed;
    rotaryGroup.rotation.y += (animTarget.rotaryAngle - rotaryGroup.rotation.y) * lerpSpeed;
    liftGroup.position.y += (animTarget.liftY - liftGroup.position.y) * lerpSpeed;

    // 工件同步
    if (animTarget.workpieceAttached) {
      const cupWorld = new THREE.Vector3(0, -1.38, 0);
      liftGroup.localToWorld(cupWorld);
      workpiece.position.copy(cupWorld);
      workpiece.rotation.y = rotaryGroup.rotation.y;
    } else if (animTarget.chuteSlideT >= 0 && animTarget.chuteSlideT < 1) {
      animTarget.chuteSlideT += dt * 1.4;
      workpiece.position.set(0.6 + animTarget.chuteSlideT * 2.0, 0.58 - animTarget.chuteSlideT * 0.3, 0);
      workpiece.rotation.y = 0;
    } else {
      workpiece.position.lerp(animTarget.workpiecePos, lerpSpeed);
      workpiece.rotation.y += (animTarget.workpieceRotY - workpiece.rotation.y) * lerpSpeed;
    }

    // 燈號與感測器發光
    redLampMat.emissiveIntensity = animTarget.redOn ? 1.4 : 0.08;
    yellowLampMat.emissiveIntensity = animTarget.yellowOn ? 1.4 : 0.08;
    greenLampMat.emissiveIntensity = animTarget.greenOn ? 1.4 : 0.08;
    vacuumRingMat.emissiveIntensity = animTarget.vacuumOn ? 1.6 : 0.0;
    sensorLedMat.color.setHex(animTarget.sensorLeft ? 0xf59e0b : 0x38bdf8);

    renderer.render(scene, camera);
  }
  requestAnimationFrame(animate);

  window.addEventListener("resize", () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
  });
})();
