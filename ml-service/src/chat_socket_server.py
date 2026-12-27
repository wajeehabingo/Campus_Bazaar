import socketio
from aiohttp import web

sio = socketio.AsyncServer(async_mode="aiohttp", cors_allowed_origins="*")
app = web.Application()
sio.attach(app)

@sio.on("connect")
async def on_connect(sid, environ):
    print("Connected:", sid)

@sio.on("send_message")
async def on_send_message(sid, data):
    print("Broadcasting message:", data)
    await sio.emit("receive_message", data, skip_sid=sid)

@sio.on("disconnect")
async def on_disconnect(sid):
    print("Disconnected:", sid)

if __name__ == "__main__":
    web.run_app(app, host="127.0.0.1", port=3001)