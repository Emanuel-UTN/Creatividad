import { DurableObject } from "cloudflare:workers";
const headers = {"Access-Control-Allow-Origin":"https://emanuel-utn.github.io","Cache-Control":"no-store"};
const reply = (data,status=200) => Response.json(data,{status,headers});
const alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
export class Room extends DurableObject {
  async fetch(request) {
    const {action,code,link,key,owner} = await request.json();
    const db = this.ctx.storage;
    const room = await db.get("room");
    const now = Date.now();
    if (action === "create") {
      if (room) return reply({},409);
      const token = crypto.randomUUID();
      const expires = now + 900000;
      await db.put("room",{link,key,owner:token,expires});
      await db.setAlarm(expires);
      return reply({code,owner:token});
    }
    if (!room || room.expires <= now) return reply({},404);
    if (action === "join") return reply({link:room.link,key:room.key});
    if (owner !== room.owner) return reply({},403);
    await db.deleteAll();
    return reply({});
  }
  async alarm() { await this.ctx.storage.deleteAll(); }
}
export default {
  async fetch(req,env) {
    if (req.method !== "POST" || new URL(req.url).pathname !== "/" ||
        !(Number(req.headers.get("content-length")) > 0 && Number(req.headers.get("content-length")) <= 512)) return reply({},400);
    if (!(await env.LIMIT.limit({key:req.headers.get("CF-Connecting-IP") || "local"})).success) return reply({},429);
    const data = await req.json().catch(()=>null);
    if (!data || !["create","join","close"].includes(data.action)) return reply({},400);
    if (data.action === "create") {
      if (!/^https:\/\/[a-z0-9-]{1,63}\.trycloudflare\.com$/.test(data.link) || !/^[\w-]{24}$/.test(data.key)) return reply({},400);
      data.code = Array.from(crypto.getRandomValues(new Uint8Array(9)),n=>alphabet[n%32]).join("");
    }
    if (!/^[A-HJ-NP-Z2-9]{9}$/.test(data.code)) return reply({},400);
    return env.ROOMS.getByName(data.code).fetch("https://room/",{method:"POST",body:JSON.stringify(data)});
  }
};
