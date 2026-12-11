<script lang="ts">
import type { ControlTarget } from "@/domain/deployments/controls";
import type { TargetMigrations } from "@/domain/deployments/migrations";

/** Defines an environment's Migrations panel. */
export interface MigrationsPanelProps {
  /** The environment's target. */
  readonly target: string;
  /** What the target last learned about each migration set, from its state. */
  readonly migrations: TargetMigrations | null | undefined;
  /** The environment a database or set reset, or a copy, acts on; none offers neither (Wheelhouse itself keeps its
   * data). */
  readonly control?: ControlTarget | null;
}
</script>

<script setup lang="ts">
import { computed, ref } from "vue";
import { Copy, DatabaseZap, Eraser, ShieldCheck } from "lucide-vue-next";
import { Button } from "@wod-sdk-beta/fe/presentation/actions";
import { InertPill, RelativeTime } from "@wod-sdk-beta/fe/presentation/display";
import { Alert } from "@wod-sdk-beta/fe/presentation/feedback";

import { useDeploymentTargets, useMigrationsCheck } from "@/application/deployments";
import { ReleaseSets } from "@/domain/deployments";
import { ControlOperation, ServiceControls, type ControlRequest } from "@/domain/deployments/controls";
import { MigrationRules, type MigrationCheck, type MigrationSetReading } from "@/domain/deployments/migrations";
import { failureReason } from "@/integration/common";
import { InfoPopover, StatusPill } from "@/presentation/common/components";
import ControlConfirmModal from "@/presentation/deployments/components/ControlConfirmModal.vue";

/**
 * An environment's migration sets as its target last read them (migrations spec M38 stage 1): per set its name, level,
 * newest migration with its kind, its state against the release, and which release read it when. Check now runs
 * `migrate check` from the image the environment runs (`GET /api/deployments/targets/{target}/migrations`, up to about
 * 90 seconds), shows any item that did not pass, and reads the target's state again. Reset database drops and creates
 * the environment's database again after a snapshot (v0.9); each set's Reset rolls only that set back to 0 with the
 * running release's own scripts and stops only the service hosting it. Copy from… replaces the database with another
 * environment's on the same server, picked among the targets that server runs, after the same snapshot; the source must
 * be stopped first. Dev asks once, prod for its target ID typed and a reason; the next deploy's migrate step builds or
 * reads the schema. The page keys the panel by target, so a check's answer never follows the owner to another
 * environment.
 */
defineOptions({ name: "MigrationsPanel" });
const props = defineProps<MigrationsPanelProps>();
defineSlots<{}>();

const check = useMigrationsCheck();
const targets = useDeploymentTargets();
/** The environments a copy may read from: the other targets on this one's server. */
const sources = computed(() =>
  props.control ? ServiceControls.copySources(props.control, targets.data.value ?? []) : [],
);
/** The last check's answer. */
const result = ref<MigrationCheck | null>(null);
const sets = computed(() => MigrationRules.setsOf(props.migrations));
/** Rows name their service only when the sets come from several. */
const namesService = computed(() => MigrationRules.spansServices(sets.value));
const failures = computed(() => (result.value ? MigrationRules.failures(result.value) : []));
const blocking = computed(() => failures.value.some(MigrationRules.isBlocking));
/** The database reset or copy the owner is confirming. */
const reset = ref<ControlRequest | null>(null);
const confirmingReset = ref(false);

/** Asks to confirm a reset of the environment's database, or of one set alone. @internal */
function askReset(set?: MigrationSetReading): void {
  if (!props.control) return;
  reset.value = {
    target: props.control,
    operation: ControlOperation.Reset,
    service: null,
    set: set ? { name: set.name, service: set.service } : null,
  };
  confirmingReset.value = true;
}

/** Asks to confirm a copy of another environment's database into this one's; the dialog picks the source. @internal */
function askCopy(): void {
  if (!props.control) return;
  reset.value = { target: props.control, operation: ControlOperation.Copy, service: null, from: null };
  confirmingReset.value = true;
}

/** Runs Check now; its answer replaces the last one. @internal */
async function checkNow(): Promise<void> {
  if (check.loading.value) return;
  result.value = null;
  const answer = await check.mutateAsync({ target: props.target });
  if (answer.ok) result.value = answer.value;
}
</script>

<template>
  <section class="wh-glass rounded-2xl border border-border p-5" aria-labelledby="migrations-heading" data-info-scope>
    <div class="mb-3 flex flex-wrap items-center gap-2">
      <div class="flex items-center gap-1">
        <h3 id="migrations-heading" class="flex items-center gap-2 text-sm font-semibold">
          <DatabaseZap :size="16" aria-hidden="true" />Migrations
        </h3>
        <InfoPopover title="Migrations">
          <p>
            Each migration set in this environment's databases: its level, the newest migration and its kind, and its state
            against the release — current, ahead but compatible (as after a roll back), or one the release refuses to run
            on. Read by the latest rollout's migrate step, a rollback gate, or Check now.
          </p>
          <p class="mt-2">
            Check now runs a write-free check from the image the environment runs, up to a minute and a half; it is refused
            while a rollout runs.
          </p>
          <p class="mt-2">
            Reset database snapshots the environment's database, drops it and creates it again, empty, and stops every
            service. The next deploy's migrate step builds the schema and starts them again.
          </p>
          <p class="mt-2">
            A set's Reset rolls only that set back to level 0 with the release the environment runs, after the same
            snapshot, and stops only the service hosting it; the other services and the rest of the database keep their
            data. Use it when a set's history no longer matches the release, as after a migration rewritten in place.
          </p>
          <p class="mt-2">
            Copy from… replaces this environment's database with another environment's on the same server, after the same
            snapshot, and stops every service; stop the source first. The copy checks every table's row count against the
            source and marks the sets behind, so the next deploy's migrate step reads the copied schema and starts them.
          </p>
        </InfoPopover>
      </div>
      <Button
        size="sm"
        variant="outline"
        tone="neutral"
        class="ms-auto max-md:min-h-11"
        :is-loading="check.loading.value"
        @click="checkNow"
      >
        <template #leading><ShieldCheck :size="14" /></template>Check now
      </Button>
      <Button v-if="props.control" size="sm" variant="outline" tone="danger" class="max-md:min-h-11" @click="askReset()">
        <template #leading><Eraser :size="14" /></template>Reset database
      </Button>
      <Button
        v-if="props.control"
        size="sm"
        variant="outline"
        tone="danger"
        class="max-md:min-h-11"
        :is-disabled="!sources.length"
        :title="sources.length ? 'Replace this database with a copy from this server' : 'No other environment runs on this server'"
        @click="askCopy"
      >
        <template #leading><Copy :size="14" /></template>Copy from…
      </Button>
    </div>
    <div aria-live="polite" class="empty:hidden mb-3 flex flex-col gap-2">
      <Alert
        v-if="check.error.value"
        severity="danger"
        title="Check unavailable"
        :description="failureReason(check.error.value)"
      />
      <Alert v-else-if="failures.length" :severity="blocking ? 'danger' : 'warning'" title="Check did not pass">
        <ul role="list" class="mt-1 flex flex-col gap-1 text-sm">
          <li v-for="item in failures" :key="item.service" class="break-words">
            <span class="font-medium">{{ item.service }}</span> · {{ item.status
            }}<template v-if="item.detail">: {{ item.detail }}</template>
          </li>
        </ul>
      </Alert>
      <p v-else-if="result && !result.items.length" class="text-sm text-muted-foreground">
        Nothing to check in {{ ReleaseSets.text(result.release) || "this release" }}
      </p>
    </div>
    <ul role="list" class="flex flex-col gap-2" aria-label="Migration sets">
      <li
        v-for="set in sets"
        :key="`${set.service}/${set.name}`"
        class="flex flex-wrap items-center gap-x-3 gap-y-1.5 rounded-xl border border-border bg-card px-3 py-2 text-sm"
      >
        <span class="min-w-0 font-medium break-all"
          ><span v-if="namesService" class="font-normal text-muted-foreground">{{ set.service }} · </span
          >{{ MigrationRules.nameOf(set) }}</span
        >
        <span class="text-xs text-muted-foreground tabular-nums">level {{ set.level ?? "—" }}</span>
        <span v-if="set.newestLabel" class="flex min-w-0 items-center gap-1.5">
          <span class="truncate font-mono text-xs" :title="set.newestLabel">{{ set.newestLabel }}</span>
          <InertPill v-if="set.newestKind" size="sm" :variant="set.newestKind === 'contract' ? 'warning' : 'outline'">{{
            set.newestKind
          }}</InertPill>
        </span>
        <StatusPill :state="MigrationRules.stateOf(set.state)" :label="MigrationRules.wordOf(set.state)" />
        <span class="text-xs text-muted-foreground sm:ms-auto"
          ><template v-if="set.release">{{ ReleaseSets.text(set.release) }} · </template
          >{{ MigrationRules.sourceOf(set.source) }} <RelativeTime :value="set.at"
        /></span>
        <Button
          v-if="props.control"
          size="sm"
          variant="ghost"
          tone="danger"
          class="max-md:min-h-11"
          :aria-label="`Reset the ${set.name} migrations`"
          :title="`Roll ${set.name} back to level 0; only ${set.service} stops`"
          @click="askReset(set)"
        >
          <template #leading><Eraser :size="14" /></template>Reset
        </Button>
      </li>
    </ul>
    <ControlConfirmModal
      :open="confirmingReset"
      :request="reset"
      :sources="sources"
      @update:open="confirmingReset = $event"
    />
  </section>
</template>
