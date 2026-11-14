/*
 * EdgePals Edge Lab - scaled re-simulation (browser and Node).
 *
 * A port of the EdgePals P14 simulator (Assets/EdgePals/Scripts/Edge/Simulation/
 * EdgeEnvironment.cs and Strategies.cs) with the same node parameters, so the number of
 * mobiles can be changed. Differences from the Unity runner, on purpose:
 *   - every mobile has its own phone CPU ("Local"); Edge 1, Edge 2 and the Cloud are shared;
 *   - the seeded random generator is a different (but also seeded, repeatable) algorithm.
 * The task streams are the REAL recorded race events (type and time per racer); mobile k
 * replays racer (k mod 4) of a race, later mobiles use the other races and small time offsets.
 * Everything here is SIMULATED: nothing is sent to any server.
 */
(function (root) {
  "use strict";

  const LOCAL = 0, EDGE1 = 1, EDGE2 = 2, CLOUD = 3;
  // Values from the node assets that config.json does not export.
  const NODE_EXTRA = [
    { capacity: 1, computeSpeed: 0.35, localBandwidthMbps: 1000, failure: 0 },
    { capacity: 4, computeSpeed: 1.0, failure: 0.003 },
    { capacity: 6, computeSpeed: 1.5, failure: 0.002 },
    { capacity: 64, computeSpeed: 3.0, failure: 0.0002 }
  ];
  const BACKLOG_UNIT_MS = 100;

  function rng(seed) {
    let a = seed >>> 0;
    return function () {
      a = (a + 0x6D2B79F5) >>> 0;
      let t = a;
      t = Math.imul(t ^ (t >>> 15), t | 1);
      t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
  }

  function makeNode(cfg, kindIndex, seed) {
    const extra = NODE_EXTRA[kindIndex];
    return {
      kind: kindIndex, cfg,
      isLocal: kindIndex === LOCAL,
      capacity: extra.capacity || cfg.capacity || 1,
      speed: cfg.computeSpeed || extra.computeSpeed,
      failure: cfg.failureProbabilityPerSecond != null ? cfg.failureProbabilityPerSecond : extra.failure,
      localBw: extra.localBandwidthMbps || 1000,
      random: rng(seed),
      oneWay: 0, bw: cfg.bandwidthMbps, bg: cfg.loadBase, available: true, downUntil: 0,
      nextBurst: 0, burstEnd: 0,
      slots: new Float64Array(Math.max(1, extra.capacity || cfg.capacity || 1))
    };
  }

  function loadAt(n, t) {
    const p = n.cfg, s = t / 1000;
    switch (p.loadPattern) {
      case "Sine": return p.loadBase + p.loadAmplitude * Math.sin(s * 2 * Math.PI / p.loadPeriodSeconds);
      case "Step": return p.loadBase + ((Math.floor(s / (p.loadPeriodSeconds * 0.5)) % 2 === 0) ? -p.loadAmplitude : p.loadAmplitude);
      case "Bursty":
        if (t >= n.nextBurst && t >= n.burstEnd) {
          n.burstEnd = n.nextBurst + p.burstSeconds * 1000;
          n.nextBurst = n.burstEnd + (0.5 + n.random()) * p.loadPeriodSeconds * 1000;
        }
        return p.loadBase + (t < n.burstEnd && t >= n.burstEnd - p.burstSeconds * 1000 ? p.loadAmplitude : 0);
      default: return p.loadBase;
    }
  }

  function tick(n, t, tickMs) {
    const p = n.cfg;
    const jitter = (n.random() - n.random()) * p.jitterMs;
    n.oneWay = n.isLocal ? 0 : Math.max(0.1, p.oneWayLatencyMs + jitter);
    const variation = (n.random() * 2 - 1) * p.bandwidthVariation;
    n.bw = n.isLocal ? n.localBw : Math.max(0.1, p.bandwidthMbps * (1 + variation));
    n.bg = Math.min(1, Math.max(0, loadAt(n, t)));
    if (!n.available && t >= n.downUntil) n.available = true;
    else if (n.available && n.random() < n.failure * (tickMs / 1000)) {
      n.available = false;
      n.downUntil = t + p.recoverySeconds * 1000;
    }
  }

  function occupancy(n, now) {
    let backlog = 0;
    for (let i = 0; i < n.slots.length; i++) backlog += Math.max(0, n.slots[i] - now);
    return backlog / (n.slots.length * BACKLOG_UNIT_MS);
  }

  function compute(n, task, now, responseBytes) {
    const upload = n.isLocal ? 0 : task.payload * 8 / (n.bw * 1000);
    const download = n.isLocal ? 0 : responseBytes * 8 / (n.bw * 1000);
    const arrival = now + n.oneWay + upload;
    let slot = 0;
    for (let i = 1; i < n.slots.length; i++) if (n.slots[i] < n.slots[slot]) slot = i;
    const wait = Math.max(0, n.slots[slot] - arrival);
    const processing = task.compute / n.speed * (1 + (n.cfg.loadPenalty != null ? n.cfg.loadPenalty : 1) * n.bg);
    return { slot, upload, wait, processing, arrival, response: n.oneWay + upload + wait + processing + download + n.oneWay };
  }

  function minMax(v, lo, hi) { const r = hi - lo; return r > 1e-6 ? Math.min(1, Math.max(0, (v - lo) / r)) : 0; }

  function choose(strategy, weights, task, obs) {
    if (strategy === "CloudOnly") return { node: CLOUD };
    if (strategy === "NearestEdge") {
      const near = obs[EDGE1].baseLat <= obs[EDGE2].baseLat ? EDGE1 : EDGE2, far = near === EDGE1 ? EDGE2 : EDGE1;
      return { node: obs[near].available ? near : obs[far].available ? far : CLOUD };
    }
    if (strategy === "LoadBased") {
      const e1 = obs[EDGE1], e2 = obs[EDGE2];
      if (e1.available && e2.available) return { node: e1.load <= e2.load ? EDGE1 : EDGE2 };
      return { node: e1.available ? EDGE1 : e2.available ? EDGE2 : CLOUD };
    }
    // Adaptive
    let minLat = Infinity, maxLat = -Infinity, minLoad = Infinity, maxLoad = -Infinity, minBw = Infinity, maxBw = -Infinity, candidates = 0;
    for (const o of obs) {
      if (!o.available) continue;
      candidates++;
      minLat = Math.min(minLat, o.lat); maxLat = Math.max(maxLat, o.lat);
      minLoad = Math.min(minLoad, o.load); maxLoad = Math.max(maxLoad, o.load);
      minBw = Math.min(minBw, o.bw); maxBw = Math.max(maxBw, o.bw);
    }
    const scores = [NaN, NaN, NaN, NaN];
    let best = -1, bestAny = -1;
    for (let i = 0; i < 4; i++) {
      const o = obs[i];
      if (!o.available) continue;
      const score = weights.a * minMax(o.lat, minLat, maxLat) + weights.b * minMax(o.load, minLoad, maxLoad) +
        weights.g * (1 - minMax(o.bw, minBw, maxBw));
      scores[i] = score;
      if (bestAny < 0 || score < scores[bestAny]) bestAny = i;
      if (o.est <= task.deadline && (best < 0 || score < scores[best])) best = i;
    }
    return { node: candidates === 0 ? CLOUD : best >= 0 ? best : bestAny, scores };
  }

  /** Builds the task stream for N mobiles from the recorded runs (time-sorted). */
  function buildStreams(data, raceIndex, mobiles, decodeRun) {
    const races = data.races.map(r => r.id);
    const perRacer = {};
    function stream(race, racer) {
      const key = race + "#" + racer;
      if (!perRacer[key]) {
        const run = decodeRun(race, "CloudOnly");
        const out = [];
        for (let i = 0; i < run.n; i++) if (run.mob[i] === racer) out.push([run.t[i], run.type[i]]);
        perRacer[key] = out;
      }
      return perRacer[key];
    }
    const events = [];
    for (let k = 0; k < mobiles; k++) {
      const group = Math.floor(k / 4);
      const race = races[(raceIndex + group) % races.length];
      const offset = group === 0 ? 0 : 137 * group + 61 * (k % 4);  // later groups start slightly later
      for (const [t, type] of stream(race, k % 4)) events.push([t + offset, type, k]);
    }
    events.sort((a, b) => a[0] - b[0]);
    return events;
  }

  /**
   * Runs one strategy for N mobiles. Returns columns in the same shape the dashboard draws
   * (t, type, mob, node, resp, met, lat, load, up, queue, proc, s, duration).
   */
  function simulate(data, opts) {
    const { strategy, weights, mobiles, seed, events } = opts;
    const tickMs = 100, responseBytes = 64;
    const shared = [null, makeNode(data.nodes[1], EDGE1, seed * 7919 + 1), makeNode(data.nodes[2], EDGE2, seed * 7919 + 2),
      makeNode(data.nodes[3], CLOUD, seed * 7919 + 3)];
    const locals = [];
    for (let k = 0; k < mobiles; k++) locals.push(makeNode(data.nodes[0], LOCAL, seed * 104729 + 31 * k + 11));
    const all = shared.slice(1).concat(locals);
    let nextTick = 0;
    function advanceTo(now) { while (nextTick <= now) { for (const n of all) tick(n, nextTick, tickMs); nextTick += tickMs; } }

    const n = events.length;
    const out = {
      n, t: new Float64Array(n), type: new Uint8Array(n), mob: new Uint16Array(n), node: new Uint8Array(n),
      resp: new Float32Array(n), met: new Uint8Array(n), lat: new Float32Array(n), load: new Float32Array(n),
      up: new Float32Array(n), queue: new Float32Array(n), proc: new Float32Array(n), s: new Array(n).fill(0), duration: 0
    };
    const types = data.taskTypes;
    const obs = [{}, {}, {}, {}];
    for (let i = 0; i < n; i++) {
      const [t, typeIndex, mob] = events[i];
      advanceTo(t);
      const tt = types[typeIndex];
      const task = { payload: tt.payloadBytes, compute: tt.computeMs, deadline: tt.deadlineMs };
      const nodes = [locals[mob], shared[1], shared[2], shared[3]];
      for (let j = 0; j < 4; j++) {
        const nd = nodes[j], o = obs[j];
        o.available = nd.available && !(nd.isLocal && opts.serverOnly);
        o.lat = nd.oneWay * 2;
        o.baseLat = nd.isLocal ? 0 : nd.cfg.oneWayLatencyMs * 2;
        o.bw = nd.bw;
        o.load = nd.bg + occupancy(nd, t);
        o.est = compute(nd, task, t, responseBytes).response;
      }
      const d = choose(strategy, weights, task, obs);
      const target = nodes[d.node];
      out.t[i] = t; out.type[i] = typeIndex; out.mob[i] = mob; out.node[i] = d.node;
      out.lat[i] = target.oneWay * 2; out.load[i] = target.bg + occupancy(target, t);
      if (!target.available) {
        out.resp[i] = task.deadline * 2; out.met[i] = 0;
      } else {
        const c = compute(target, task, t, responseBytes);
        target.slots[c.slot] = c.arrival + c.wait + c.processing;
        out.resp[i] = c.response; out.met[i] = c.response <= task.deadline ? 1 : 0;
        out.up[i] = c.upload; out.queue[i] = c.wait; out.proc[i] = c.processing;
      }
      if (d.scores) out.s[i] = d.scores.map(v => isNaN(v) ? -1 : Math.round(v * 1000));
    }
    out.duration = n ? out.t[n - 1] : 0;
    return out;
  }

  /** Summary numbers for one simulated run. */
  function summarize(run) {
    const n = run.n, resp = Array.from(run.resp).sort((a, b) => a - b), share = [0, 0, 0, 0];
    let sum = 0, miss = 0;
    for (let i = 0; i < n; i++) { sum += run.resp[i]; miss += run.met[i] ? 0 : 1; share[run.node[i]]++; }
    return {
      tasks: n, mean: n ? sum / n : 0, p95: n ? resp[Math.min(n - 1, Math.floor(n * 0.95))] : 0,
      missPct: n ? miss / n * 100 : 0, share: share.map(v => n ? v / n : 0)
    };
  }

  root.EdgeSim = { simulate, summarize, buildStreams, NODE_EXTRA };
})(typeof window !== "undefined" ? window : globalThis);
