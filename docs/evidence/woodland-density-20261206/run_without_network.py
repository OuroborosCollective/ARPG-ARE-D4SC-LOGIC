#!/usr/bin/env python3
"""Run one local verification command under an inherited, fail-closed seccomp network deny filter."""
import ctypes
import ctypes.util
import errno
import json
import os
import socket
import sys

if len(sys.argv) < 2:
    raise SystemExit("usage: run_without_network.py COMMAND [ARG ...]")
library = ctypes.util.find_library("seccomp")
if not library:
    raise SystemExit("libseccomp is required; command was not started")
lib = ctypes.CDLL(library, use_errno=True)
lib.seccomp_init.argtypes = [ctypes.c_uint32]
lib.seccomp_init.restype = ctypes.c_void_p
lib.seccomp_syscall_resolve_name.argtypes = [ctypes.c_char_p]
lib.seccomp_syscall_resolve_name.restype = ctypes.c_int
lib.seccomp_rule_add.argtypes = [ctypes.c_void_p, ctypes.c_uint32, ctypes.c_int, ctypes.c_uint]
lib.seccomp_rule_add.restype = ctypes.c_int
lib.seccomp_load.argtypes = [ctypes.c_void_p]
lib.seccomp_load.restype = ctypes.c_int
lib.seccomp_release.argtypes = [ctypes.c_void_p]
lib.seccomp_release.restype = None
libc = ctypes.CDLL(None, use_errno=True)
libc.prctl.argtypes = [ctypes.c_int, ctypes.c_ulong, ctypes.c_ulong, ctypes.c_ulong, ctypes.c_ulong]
libc.prctl.restype = ctypes.c_int
ctx = lib.seccomp_init(0x7FFF0000)  # SCMP_ACT_ALLOW; explicit network operations below return EPERM.
if not ctx:
    raise SystemExit("seccomp_init failed; command was not started")
names = [
    "socket", "socketcall", "connect", "bind", "listen", "accept", "accept4",
    "sendto", "recvfrom", "sendmsg", "recvmsg", "sendmmsg", "recvmmsg",
    "io_uring_setup", "io_uring_enter", "io_uring_register",
]
installed = []
try:
    for name in names:
        number = lib.seccomp_syscall_resolve_name(name.encode("ascii"))
        if number < 0:
            continue  # Some architectures do not expose socketcall or io_uring.
        result = lib.seccomp_rule_add(ctx, 0x00050000 | errno.EPERM, number, 0)
        if result != 0:
            raise SystemExit("Cannot deny " + name + "; command was not started")
        installed.append(name)
    if not {"socket", "connect", "sendmsg"}.issubset(installed):
        raise SystemExit("Required network syscalls are unavailable; command was not started")
    if libc.prctl(38, 1, 0, 0, 0) != 0:  # PR_SET_NO_NEW_PRIVS; inherited across fork and exec.
        raise SystemExit("PR_SET_NO_NEW_PRIVS failed; command was not started")
    os.closerange(3, 1048576)  # Do not let the command reuse an inherited network descriptor.
    if lib.seccomp_load(ctx) != 0:
        raise SystemExit("seccomp_load failed; command was not started")
finally:
    lib.seccomp_release(ctx)

probes = {}
# Anonymous connected socket pairs are local IPC used by Node's child-process pipes.
# New sockets, connect/bind/sendto and io_uring stay denied, so no remote endpoint can be opened.
pair = socket.socketpair()
pair[0].close()
pair[1].close()
for family, label in ((socket.AF_INET, "IPv4"), (socket.AF_INET6, "IPv6"), (socket.AF_UNIX, "Unix")):
    try:
        handle = socket.socket(family, socket.SOCK_STREAM)
    except OSError as error:
        if error.errno != errno.EPERM:
            raise SystemExit("Unexpected socket probe result; command was not started")
        probes[label] = "denied:EPERM"
    else:
        handle.close()
        raise SystemExit("Socket probe escaped the filter; command was not started")
os.environ["CODEX_SDLC_NETWORK_POLICY"] = "disabled"
os.environ["DOTNET_EnableDiagnostics"] = "0"
os.environ["DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER"] = "1"
os.environ["MSBUILDDISABLENODEREUSE"] = "1"
os.environ["UseSharedCompilation"] = "false"
print(json.dumps({"network_enforcement": "linux-seccomp", "no_new_privileges": True,
                  "inherited_fds_above_stderr_closed": True, "socket_probes": probes,
                  "anonymous_local_socketpair_ipc": "allowed",
                  "denied_syscalls": installed}), file=sys.stderr, flush=True)
os.execvp(sys.argv[1], sys.argv[1:])
