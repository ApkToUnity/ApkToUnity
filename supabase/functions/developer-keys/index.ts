import { createClient } from "npm:@supabase/supabase-js@2";

const cors = {
  "Access-Control-Allow-Origin": "https://apktounity.github.io",
  "Access-Control-Allow-Headers": "authorization, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
  "Content-Type": "application/json",
};

const reply = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: cors });

async function sha256(value: string): Promise<string> {
  const bytes = new TextEncoder().encode(value);
  const digest = await crypto.subtle.digest("SHA-256", bytes);
  return Array.from(new Uint8Array(digest))
    .map((b) => b.toString(16).padStart(2, "0"))
    .join("");
}

function randomSecret(prefix: string): string {
  const bytes = crypto.getRandomValues(new Uint8Array(32));
  const encoded = btoa(String.fromCharCode(...bytes))
    .replace(/\\+/g, "-").replace(/\\//g, "_").replace(/=+$/g, "");
  return prefix + encoded;
}

Deno.serve(async (req: Request) => {
  if (req.method === "OPTIONS") return new Response("ok", { headers: cors });
  if (req.method !== "POST") return reply({ error: "Method not allowed" }, 405);

  const url = Deno.env.get("SUPABASE_URL");
  const serviceKey = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY");
  if (!url || !serviceKey) return reply({ error: "Developer key service is not configured." }, 503);

  let body: { action?: string; name?: string; managementSecret?: string };
  try { body = await req.json(); }
  catch { return reply({ error: "Invalid JSON body." }, 400); }

  const admin = createClient(url, serviceKey, {
    auth: { persistSession: false, autoRefreshToken: false },
  });

  if (body.action === "create") {
    const name = (body.name ?? "").trim();
    if (name.length < 1 || name.length > 80) {
      return reply({ error: "Key name must be between 1 and 80 characters." }, 400);
    }

    const ip = req.headers.get("cf-connecting-ip") ?? req.headers.get("x-real-ip") ?? "unknown";
    const allowed = await admin.rpc("consume_developer_key_creation_limit", {
      p_ip_hash: await sha256(ip),
    });
    if (allowed.error) return reply({ error: "Could not check the creation limit. Try again later." }, 503);
    if (!allowed.data) return reply({ error: "Creation limit reached. Try again in 24 hours." }, 429);

    const token = randomSecret("atu_live_");
    const managementSecret = randomSecret("atu_manage_");
    const { data, error } = await admin
      .from("developer_api_keys")
      .insert({
        user_id: null,
        name,
        key_prefix: token.slice(0, 16),
        key_hash: await sha256(token),
        management_secret_hash: await sha256(managementSecret),
      })
      .select("id, name, key_prefix, created_at")
      .single();

    if (error || !data) return reply({ error: "Could not create the API key." }, 500);
    return reply({
      key: token,
      managementSecret,
      warning: "Save both values now. The API key and management secret are shown only once.",
      apiKey: data,
    }, 201);
  }

  const managementSecret = (body.managementSecret ?? "").trim();
  if (!managementSecret.startsWith("atu_manage_") || managementSecret.length < 40) {
    return reply({ error: "Enter the management secret saved when this key was created." }, 401);
  }
  const secretHash = await sha256(managementSecret);
  const { data: ownedKey, error: lookupError } = await admin
    .from("developer_api_keys")
    .select("id, name, key_prefix, created_at, last_used_at, expires_at, revoked_at")
    .eq("management_secret_hash", secretHash)
    .maybeSingle();
  if (lookupError) return reply({ error: "Could not verify the management secret." }, 500);
  if (!ownedKey) return reply({ error: "Management secret not found." }, 401);

  if (body.action === "list") return reply({ apiKeys: [ownedKey] });

  if (body.action === "revoke") {
    if (ownedKey.revoked_at) return reply({ error: "This key is already revoked." }, 409);
    const { error } = await admin
      .from("developer_api_keys")
      .update({ revoked_at: new Date().toISOString() })
      .eq("id", ownedKey.id)
      .eq("management_secret_hash", secretHash)
      .is("revoked_at", null);
    if (error) return reply({ error: "Could not revoke this key." }, 500);
    return reply({ revoked: true });
  }

  return reply({ error: "Unknown action. Use create, list, or revoke." }, 400);
});
