"""Windows loopback-only real TCP/UDP load test; launches and stops its own server.

No Unity physics is simulated. Uses four clients per room, valid 30Hz input and
four-character snapshots, automatic heartbeat/phase-ready, and checks item grants.
Only Python's standard library is required. Output goes under Server/docs/.
"""
import argparse
import asyncio
import collections
import ctypes
from ctypes import wintypes
import datetime
import json
import os
from pathlib import Path
import socket
import statistics
import struct
import subprocess
import time

ROOT = Path(__file__).resolve().parents[1]
ADDRESS = "127.0.0.1"
CHARACTER = struct.Struct("<III10fHBH4IH4I")
INPUT = struct.Struct("<IbbHhHHIIIIhhh")
assert CHARACTER.size == 91 and INPUT.size == 36


def packet(identifier, payload=b"", sequence=None):
    if sequence is not None:
        return struct.pack("<HHI", 8 + len(payload), identifier, sequence) + payload
    return struct.pack("<HH", 4 + len(payload), identifier) + payload


def summary(values):
    if not values:
        return {"count": 0}
    data = sorted(values)
    return {"count": len(data), "mean": round(statistics.mean(data), 3),
            "p95": round(data[int((len(data)-1)*.95)], 3),
            "p99": round(data[int((len(data)-1)*.99)], 3), "max": round(data[-1], 3)}


class MemoryCounters(ctypes.Structure):
    _fields_ = [("cb", wintypes.DWORD), ("faults", wintypes.DWORD)] + [
        (name, ctypes.c_size_t) for name in
        ("peak_rss", "rss", "peak_paged", "paged", "peak_nonpaged", "nonpaged", "pagefile", "peak_pagefile")]


def resources(process):
    handle = wintypes.HANDLE(int(process._handle))
    times = [wintypes.FILETIME() for _ in range(4)]
    if not ctypes.windll.kernel32.GetProcessTimes(handle, *(ctypes.byref(x) for x in times)):
        raise ctypes.WinError()
    cpu = sum((x.dwHighDateTime << 32) + x.dwLowDateTime for x in times[2:]) / 10_000_000
    memory = MemoryCounters()
    memory.cb = ctypes.sizeof(memory)
    if not ctypes.windll.psapi.GetProcessMemoryInfo(handle, ctypes.byref(memory), memory.cb):
        raise ctypes.WinError()
    return cpu, memory.rss / 1048576


class Udp(asyncio.DatagramProtocol):
    def __init__(self, client):
        self.client = client

    def datagram_received(self, data, addr):
        c, run = self.client, self.client.run
        try:
            size, pid, _ = struct.unpack_from("<HHI", data)
            assert size == len(data)
            context = data[8:20]
            if context != c.context:
                run.errors["udp_wrong_context"] += 1
                return
            if pid == 2003:
                snapshot = struct.unpack_from("<I", data, 20)[0]
                key = (c.room, snapshot)
                sent = run.snapshots.get(key)
                if sent is not None:
                    if key in c.seen_snapshots:
                        run.errors["duplicate_snapshot"] += 1
                    else:
                        c.seen_snapshots.add(key)
                        run.snapshot_ms.append((time.perf_counter() - sent) * 1000)
            elif pid == 2001:
                if c is not c.group[0]:
                    run.errors["input_delivered_to_nonhost"] += 1
                actor = struct.unpack_from("<I", data, 20)[0]
                tick = struct.unpack_from("<I", data, 25)[0]
                sent = run.inputs.get((c.room, actor, tick))
                if sent is not None:
                    key = (actor, tick)
                    if key in c.seen_inputs:
                        run.errors["duplicate_input"] += 1
                    else:
                        c.seen_inputs.add(key)
                        run.input_ms.append((time.perf_counter() - sent) * 1000)
        except Exception as error:
            run.errors["udp_decode_" + type(error).__name__] += 1

    def error_received(self, error):
        self.client.run.errors["udp_socket_" + type(error).__name__] += 1


class Client:
    def __init__(self, run, index):
        self.run, self.index = run, index
        self.context = None
        self.entity = self.player = self.room = 0
        self.group = []
        self.starting = self.closing = False
        self.started = asyncio.Event()
        self.queues = collections.defaultdict(asyncio.Queue)
        self.grants, self.nights = {}, {}
        self.seen_snapshots, self.seen_inputs = set(), set()
        self.writer = self.transport = self.reader_task = None

    def send(self, pid, body=b"", host=False):
        self.writer.write(packet(pid, body, 1 if host else None))

    async def request(self, pid, response, body=b"", host=False):
        start = time.perf_counter()
        self.send(pid, body, host)
        data = await asyncio.wait_for(self.queues[response].get(), 15)
        code = struct.unpack_from("<H", data, 4 if host else 0)[0]
        if code:
            raise RuntimeError(f"client {self.index}: request {pid} result={code}")
        self.run.tcp_ms[str(pid)].append((time.perf_counter() - start) * 1000)
        return data

    async def connect(self):
        reader, self.writer = await asyncio.wait_for(asyncio.open_connection(ADDRESS, 10000), 10)
        self.writer.get_extra_info("socket").setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
        self.reader_task = asyncio.create_task(self.receive(reader))
        name = f"load{self.index}".encode()
        response = await self.request(900, 901, bytes([len(name)]) + name)
        self.player = struct.unpack_from("<Q", response, 2)[0]
        await self.request(2500, 2501, struct.pack("<HHQ", 4, 3, 0x53534B4452370003), True)
        self.transport, _ = await asyncio.get_running_loop().create_datagram_endpoint(
            lambda: Udp(self), local_addr=(ADDRESS, 0), remote_addr=(ADDRESS, 10001))

    async def receive(self, reader):
        try:
            while True:
                header = await reader.readexactly(4)
                size, pid = struct.unpack("<HH", header)
                if size < 4:
                    raise ValueError("invalid TCP size")
                body = await reader.readexactly(size-4)
                if pid == 902:
                    self.send(903)
                elif pid == 2502:
                    self.context = body[4:16]
                    self.entity = struct.unpack_from("<I", body, 20)[0]
                    if self.starting:
                        self.send(2503, self.context + body[34:42], True)
                elif pid == 2900:
                    self.started.set()
                elif pid == 2906:
                    loop, revision = struct.unpack_from("<II", body)
                    transition = struct.unpack_from("<I", body, 12)[0]
                    self.send(2907, struct.pack("<IIIB", loop, transition, revision, 1))
                elif pid == 2904 and body[9] == 1:
                    self.nights[(struct.unpack_from("<I", body)[0], body[8])] = time.perf_counter()
                elif pid == 2200:
                    loop, round_id, player, item = struct.unpack("<IBQI", body)
                    key = (loop, round_id, player)
                    if key in self.grants:
                        self.run.errors["duplicate_grant"] += 1
                    if not 1 <= item <= 11:
                        self.run.errors["invalid_item_id"] += 1
                    self.grants[key] = item
                    night = self.nights.get((loop, round_id))
                    if night is None:
                        self.run.errors["grant_before_night"] += 1
                    else:
                        self.run.grant_ms.append((time.perf_counter()-night)*1000)
                elif pid == 2601 and not self.closing:
                    self.run.errors["unexpected_simulation_end"] += 1
                elif pid in (901, 2501, 1001, 1005, 1011, 1017, 1003):
                    await self.queues[pid].put(body)
        except asyncio.CancelledError:
            pass
        except Exception as error:
            if not self.closing:
                self.run.errors["tcp_" + type(error).__name__] += 1

    async def close(self):
        self.closing = True
        if self.transport:
            self.transport.close()
        if self.writer:
            self.writer.close()
            try:
                await self.writer.wait_closed()
            except OSError:
                pass
        if self.reader_task:
            self.reader_task.cancel()
            await asyncio.gather(self.reader_task, return_exceptions=True)


class Run:
    def __init__(self, count, duration, process):
        self.count, self.duration, self.process = count, duration, process
        self.errors = collections.Counter()
        self.tcp_ms = collections.defaultdict(list)
        self.snapshots, self.inputs = {}, {}
        self.snapshot_ms, self.input_ms, self.grant_ms = [], [], []
        self.clients = [Client(self, i) for i in range(count)]
        self.groups = [self.clients[i:i+4] for i in range(0, count, 4)]
        self.sampled, self.lag_ms = [], []

    async def setup_room(self, group):
        host = group[0]
        title = f"load{host.index}".encode()
        reply = await host.request(1000, 1001, struct.pack("<BBBBB", 4, 3, 0, len(title), 0) + title)
        room = struct.unpack_from("<Q", reply, 2)[0]
        for client in group:
            client.room, client.group = room, group
        for guest in group[1:]:
            await guest.request(1004, 1005, struct.pack("<QB", room, 0))
        await asyncio.sleep(.1)  # Drain waiting-room authority notifications before game start.
        for guest in group[1:]:
            await guest.request(1010, 1011, b"\1")
        for client in group:
            client.starting = True
        await host.request(1016, 1017)
        await asyncio.wait_for(asyncio.gather(*(c.started.wait() for c in group)), 15)

    async def sample(self):
        last_time, (last_cpu, _) = time.perf_counter(), resources(self.process)
        while True:
            await asyncio.sleep(.5)
            now = time.perf_counter()
            cpu, rss = resources(self.process)
            self.sampled.append((now, (cpu-last_cpu)/(now-last_time)*100, rss))
            last_time, last_cpu = now, cpu

    async def execute(self):
        monitor = None
        try:
            setup_start = time.perf_counter()
            await asyncio.gather(*(c.connect() for c in self.clients))
            await asyncio.gather(*(self.setup_room(group) for group in self.groups))
            setup_seconds = time.perf_counter()-setup_start
            monitor = asyncio.create_task(self.sample())
            start = time.perf_counter()
            tick = 0
            while time.perf_counter()-start < self.duration:
                tick += 1
                due = start+(tick-1)/30
                self.lag_ms.append(max(0, time.perf_counter()-due)*1000)
                measured = time.perf_counter()-start >= 2
                for c in self.clients:
                    command = INPUT.pack(tick*2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
                    if measured:
                        self.inputs[(c.room, c.entity, tick*2)] = time.perf_counter()
                    # Sequence belongs to the endpoint, not to each packet type.
                    c.transport.sendto(packet(2000, c.context + struct.pack("<IB", c.entity, 1) + command, tick*2))
                for group in self.groups:
                    host = group[0]
                    records = b"".join(CHARACTER.pack(c.entity, 1, tick*2,
                        *([0.0]*10), 1, 0, 10000, 0, 0, 0, 0, 0, 0, 0, 0, 0) for c in group)
                    body = host.context + struct.pack("<IIIBBBB", tick, tick*2, 0, 0, 1, 4, 0) + records
                    if measured:
                        self.snapshots[(host.room, tick)] = time.perf_counter()
                    host.transport.sendto(packet(2002, body, tick*2+1))
                await asyncio.sleep(max(0, start+tick/30-time.perf_counter()))
            elapsed = time.perf_counter()-start
            await asyncio.sleep(1)  # Drain datagrams before counting missing relays.
            monitor.cancel()
            await asyncio.gather(monitor, return_exceptions=True)
            for group in self.groups:
                expected_players = {c.player for c in group}
                baseline = group[0].grants
                for c in group:
                    if not c.nights:
                        self.errors["missing_night"] += 1
                    for loop, rnd in c.nights:
                        actual = {player for l, r, player in c.grants if (l, r) == (loop, rnd)}
                        if actual != expected_players:
                            self.errors["missing_or_wrong_player_grant"] += 1
                    if c.grants != baseline:
                        self.errors["inconsistent_grants"] += 1
            expected_snapshots = len(self.snapshots)*4
            expected_inputs = len(self.inputs)
            result = {
                "clients": self.count, "rooms": len(self.groups), "duration_seconds": round(elapsed, 3),
                "setup_seconds": round(setup_seconds, 3), "actual_send_hz_per_stream": round(tick/elapsed, 2),
                "measured_udp_inbound_packets": len(self.snapshots)+len(self.inputs),
                "snapshot_expected": expected_snapshots, "snapshot_received": len(self.snapshot_ms),
                "snapshot_missing_percent": round((expected_snapshots-len(self.snapshot_ms))/max(1, expected_snapshots)*100, 4),
                "input_expected": expected_inputs, "input_received": len(self.input_ms),
                "input_missing_percent": round((expected_inputs-len(self.input_ms))/max(1, expected_inputs)*100, 4),
                "snapshot_relay_ms": summary(self.snapshot_ms), "input_relay_ms": summary(self.input_ms),
                "tcp_request_ms": {key: summary(value) for key, value in self.tcp_ms.items()},
                "grant_notifications": sum(len(c.grants) for c in self.clients),
                "grant_after_night_ms": summary(self.grant_ms), "errors": dict(self.errors),
                "server_cpu_percent_one_core": summary([x[1] for x in self.sampled]),
                "server_rss_mb": summary([x[2] for x in self.sampled]),
                "load_generator_schedule_lag_ms": summary(self.lag_ms), "server_alive": self.process.poll() is None,
            }
            return result
        finally:
            if monitor:
                monitor.cancel()
                await asyncio.gather(monitor, return_exceptions=True)
            for c in self.clients:
                c.closing = True
            await asyncio.gather(*(c.close() for c in self.clients), return_exceptions=True)


async def stage(count, duration, directory):
    # Refuse to attach to an existing server or take occupied ports.
    for port, kind in ((10000, socket.SOCK_STREAM), (10001, socket.SOCK_DGRAM)):
        with socket.socket(socket.AF_INET, kind) as probe:
            probe.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
            probe.bind((ADDRESS, port))
    directory.mkdir(parents=True)
    with (directory / "console.log").open("wb") as output:
        process = subprocess.Popen([str(ROOT / "Binary/Debug/Server.exe")], cwd=directory,
            stdin=subprocess.DEVNULL, stdout=output, stderr=subprocess.STDOUT,
            creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            for _ in range(100):
                if process.poll() is not None:
                    raise RuntimeError(f"test server exited {process.returncode}")
                try:
                    reader, writer = await asyncio.open_connection(ADDRESS, 10000)
                    writer.close()
                    await writer.wait_closed()
                    break
                except OSError:
                    await asyncio.sleep(.1)
            else:
                raise TimeoutError("server did not listen")
            result = await Run(count, duration, process).execute()
            result["server_pid"] = process.pid
            result["log_directory"] = str(directory)
            (directory / "result.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
            return result
        finally:
            # Only the process created above belongs to this test.
            if process.poll() is None:
                process.terminate()
            await asyncio.to_thread(process.wait, timeout=10)


async def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--clients", type=int, nargs="+", default=[4, 40, 100, 200])
    parser.add_argument("--duration", type=float, default=20)
    args = parser.parse_args()
    if any(n < 4 or n > 400 or n % 4 for n in args.clients) or not 12 <= args.duration <= 120:
        parser.error("clients must be multiples of 4 in 4..400; duration must be 12..120 seconds")
    directory = ROOT / "docs/load-tests" / datetime.datetime.now().strftime("%Y%m%d-%H%M%S")
    results = []
    try:
        for count in args.clients:
            print(f"START clients={count} rooms={count//4} duration={args.duration}s", flush=True)
            result = await stage(count, args.duration, directory / f"clients-{count}")
            results.append(result)
            print(json.dumps(result), flush=True)
            if result["errors"] or not result["server_alive"]:
                raise RuntimeError("functional errors detected; stopping scale-up")
            await asyncio.sleep(1)
    finally:
        directory.mkdir(parents=True, exist_ok=True)
        (directory / "summary.json").write_text(json.dumps({"logical_cpus": os.cpu_count(),
            "build": "Debug x64", "results": results}, indent=2), encoding="utf-8")
        print(f"RESULTS {directory}", flush=True)


if __name__ == "__main__":
    asyncio.run(main())
