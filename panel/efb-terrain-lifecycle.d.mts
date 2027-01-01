export type TerrainLifecycleStatus = "idle" | "starting" | "listening" | "paused" | "unavailable" | "disposed";
export function createEfbTerrainLifecycle(options?: {
    getApis?: () => unknown;
    includeCommBus?: () => unknown;
    waitMs?: number;
}): Readonly<{
    activate(view: object): Promise<TerrainLifecycleStatus>;
    deactivate(view: object): void;
    dispose(): void;
    status(): TerrainLifecycleStatus;
}>;
