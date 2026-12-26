"""Installs Windows Server 2019 (build 17763) in QEMU without any clicks, and tests DeskMate inside it.

    python3 run.py windows.iso files.zip results/

The virtual computer reaches only this script and the internet through QEMU's own network. Its password is made up for
each run, and the computer is thrown away afterwards.
"""
import http.server, os, pathlib, secrets, shutil, socket, subprocess, sys, tempfile, threading, time

iso, files, results = (pathlib.Path(p).resolve() for p in sys.argv[1:4])
here = pathlib.Path(__file__).parent
results.mkdir(parents=True, exist_ok=True)
finished = threading.Event()


class Handler(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path != "/files.zip":
            return self.send_error(404)
        self.send_response(200)
        self.send_header("Content-Length", str(files.stat().st_size))
        self.end_headers()
        with files.open("rb") as f:
            shutil.copyfileobj(f, self.wfile)

    def do_PUT(self):
        name = pathlib.PurePosixPath(self.path).name
        (results / name).write_bytes(self.rfile.read(int(self.headers["Content-Length"])))
        self.send_response(200)
        self.send_header("Content-Length", "0")
        self.end_headers()
        if name == "code":
            finished.set()

    def log_message(self, *_):
        pass


threading.Thread(target=http.server.ThreadingHTTPServer(("127.0.0.1", 8000), Handler).serve_forever, daemon=True).start()

with tempfile.TemporaryDirectory() as t:
    t = pathlib.Path(t)
    (t / "cd").mkdir()
    answers = (here / "autounattend.xml").read_text().replace("@PASSWORD@", "Aa1!" + secrets.token_hex(12))
    (t / "cd/autounattend.xml").write_text(answers)
    shutil.copy(here / "guest.ps1", t / "cd")
    subprocess.run(["genisoimage", "-quiet", "-J", "-r", "-o", t / "answers.iso", t / "cd"], check=True)
    subprocess.run(["qemu-img", "create", "-q", "-f", "qcow2", t / "disk.qcow2", "40G"], check=True)
    vm = subprocess.Popen(["qemu-system-x86_64", "-machine", "q35,accel=kvm", "-cpu", "host", "-smp", str(os.cpu_count()), "-m", "8G",
        "-drive", f"file={t}/disk.qcow2,if=none,id=d,cache=unsafe", "-device", "ide-hd,drive=d,bus=ide.0,bootindex=1",
        "-drive", f"file={iso},media=cdrom,if=none,id=w,readonly=on", "-device", "ide-cd,drive=w,bus=ide.1,bootindex=2",
        "-drive", f"file={t}/answers.iso,media=cdrom,if=none,id=a,readonly=on", "-device", "ide-cd,drive=a,bus=ide.2",
        "-nic", "user,model=e1000e", "-vga", "std", "-device", "qemu-xhci", "-device", "usb-tablet", "-display", "none",
        "-monitor", f"unix:{t}/monitor,server,nowait"])
    start = time.time()
    limit = int(os.environ.get("LIMIT_MINUTES", "40")) * 60
    shot = 0
    while not finished.wait(120) and time.time() - start < limit and vm.poll() is None:
        with socket.socket(socket.AF_UNIX) as s:
            s.connect(str(t / "monitor"))
            s.sendall(f"screendump {t}/now.ppm\n".encode())
            time.sleep(2)
        shot += 1
        subprocess.run(["convert", t / "now.ppm", "-resize", "640x", "-quality", "50", results / f"vm-{shot:02}.jpg"], check=False)
        print(f"{(time.time() - start) / 60:.0f} minutes", flush=True)
    vm.terminate()
    vm.wait(30)

for f in sorted(results.glob("*.txt")):
    print(f"\n===== {f.name} =====\n" + f.read_text("utf-8-sig", "replace"))
code = results / "code"
sys.exit(int(code.read_text().strip()) if code.exists() else "The virtual computer did not finish.")
