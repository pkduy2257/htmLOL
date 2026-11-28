"""
Web-Ready Static File Server for Unity WebGL (Dev & Release builds).
Serves exact Content-Encoding (gzip / br), Content-Type (wasm / js / data),
and Content-Length headers for .unityweb, .gz, and .br assets so UnityCache
runs with ZERO warnings in browser console.
"""

import argparse
import http.server
import os
import socketserver


class UnityWebGLHandler(http.server.SimpleHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def end_headers(self):
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Expose-Headers", "Content-Length, Content-Encoding")
        self.send_header("Vary", "Accept-Encoding")
        super().end_headers()

    def _detect_unity_headers(self, fs_path: str):
        low = fs_path.lower()
        encoding = None
        ctype = None
        if low.endswith(".br"):
            encoding = "br"
            base = low[:-3]
        elif low.endswith(".gz"):
            encoding = "gzip"
            base = low[:-3]
        elif low.endswith(".unityweb"):
            base = low[:-9]
            try:
                with open(fs_path, "rb") as f:
                    magic = f.read(2)
                if magic == b"\x1f\x8b":
                    encoding = "gzip"
            except OSError:
                encoding = None
        else:
            base = low

        if base.endswith(".wasm"):
            ctype = "application/wasm"
        elif base.endswith(".js"):
            ctype = "application/javascript; charset=utf-8"
        elif base.endswith(".data") or base.endswith(".symbols.json"):
            ctype = "application/octet-stream"
        return ctype, encoding

    def send_head(self):
        path = self.translate_path(self.path)
        if os.path.isdir(path):
            for index in ("index.html", "index.htm"):
                cand = os.path.join(path, index)
                if os.path.exists(cand):
                    path = cand
                    break
        if not os.path.isfile(path):
            body = b"Not Found"
            self.send_response(404)
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
            return None

        try:
            f = open(path, "rb")
        except OSError:
            self.send_error(404, "File not found")
            return None

        try:
            fs = os.fstat(f.fileno())
            ctype, encoding = self._detect_unity_headers(path)
            if ctype is None:
                ctype = self.guess_type(path)
            self.send_response(200)
            self.send_header("Content-Type", ctype)
            if encoding:
                self.send_header("Content-Encoding", encoding)
            self.send_header("Content-Length", str(fs.st_size))
            self.send_header("Last-Modified", self.date_time_string(fs.st_mtime))
            if path.lower().endswith(("index.html", ".loader.js")):
                self.send_header("Cache-Control", "no-cache")
            else:
                self.send_header("Cache-Control", "public, max-age=3600")
            self.end_headers()
            return f
        except Exception:
            f.close()
            raise

    def log_message(self, format, *args):
        # Quiet logging to avoid console spam during 144 FPS tests
        pass


class ThreadedTCPServer(socketserver.ThreadingMixIn, socketserver.TCPServer):
    allow_reuse_address = True
    daemon_threads = True


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8080)
    parser.add_argument("--bind", default="127.0.0.1")
    parser.add_argument("--directory", required=True)
    args = parser.parse_args()

    os.chdir(args.directory)
    with ThreadedTCPServer((args.bind, args.port), UnityWebGLHandler) as httpd:
        httpd.serve_forever()


if __name__ == "__main__":
    main()
