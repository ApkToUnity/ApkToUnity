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

function newApiKey(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(32));
  const encoded = btoa(String.fromCharCode(...bytes))
    .replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/g, "");
  return "atu_live_" + encoded;
}

Deno.serve(async (req: Request) => {
  if (req.method === "OPTIONS") return new Response("ok", { headers: cors });
  if (req.method !== "POST") return reply({ error: "Method not allowed" }, 405);

  const authHeader = req.headers.get("Authorization") ?? "";
  if (!authHeader.startsWith("Bearer ")) {
    return reply({ error: "Sign in to manage developer API keys." }, 401);
  }

  const url = Deno.env.get("SUPABASE_URL");
  const publishableKey = Deno.env.get("SUPABASE_ANON_KEY");
  const serviceKey = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY");
  if (!url || !publishableKey || !serviceKey) {
    return reply({ error: "Developer key service is not configured." }, 503);
  }

  const jwt = authHeader.slice(7);
  const authClient = createClient(url, publishableKey, {
    auth: { persistSession: false, autoRefreshToken: false },
  });
  const { data: userData, error: authError } = await authClient.auth.getUser(jwt);
  if (authError || !userData.user) {
    return reply({ error: "Your session is invalid or expired. Sign in again." }, 401);
  }

  let body: { action?: string; name?: string; keyId?: string };
  try {
    body = await req.json();
  } catch {
    return reply({ error: "Invalid JSON body." }, 400);
  }

  const admin = createClient(url, serviceKey, {
    auth: { persistSession: false, autoRefreshToken: false },
  });
  const userId = userData.user.id;

  if (body.action === "create") {
    const name = (body.name ?? "").trim();
    if (name.length < 1 || name.length > 80) {
      return reply({ error: "Key name must be between 1 and 80 characters." }, 400);
    }

    const { count, error: countError } = await admin
      .schema("private").from("developer_api_keys")
      .select("id", { count: "exact", head: true })
      .eq("user_id", userId).is("revoked_at", null);
    if (countError) return reply({ error: "Could not check your key limit." }, 500);
    if ((count ?? 0) >= 5) {
      return reply({ error: "You can have up to five active developer keys." }, 429);
    }

    const token = newApiKey();
    const { data, error } = await admin
      .schema("private").from("developer_api_keys")
      .insert({
        user_id: userId,
        name,
        key_prefix: token.slice(0, 16),
        key_hash: await sha256(token),
      })
      .select("id, name, key_prefix, created_at")
      .single();

    if (error || !data) return reply({ error: "Could not create the API key." }, 500);
    return reply({
      key: token,
      warning: "Copy this key now. It is shown only once and cannot be recovered.",
      apiKey: data,
    }, 201);
  }

  if (body.action === "list") {
    const { data, error } = await admin
      .schema("private").from("developer_api_keys")
      .select("id, name, key_prefix, created_at, last_used_at, expires_at, revoked_at")
      .eq("user_id", userId)
      .order("created_at", { ascending: false });
    if (error) return reply({ error: "Could not load your API keys." }, 500);
    return reply({ apiKeys: data ?? [] });
  }

  if (body.action === "revoke") {
    if (!body.keyId) return reply({ error: "keyId is required." }, 400);
    const { data, error } = await admin
      .schema("private").from("developer_api_keys")
      .update({ revoked_at: new Date().toISOString() })
      .eq("id", body.keyId).eq("user_id", userId)
      .is("revoked_at", null).select("id").maybeSingle();
    if (error) return reply({ error: "Could not revoke that key." }, 500);
    if (!data) return reply({ error: "Key not found or already revoked." }, 404);
    return reply({ revoked: true });
  }

  return reply({ error: "Unknown action. Use create, list, or revoke." }, 400);
});
