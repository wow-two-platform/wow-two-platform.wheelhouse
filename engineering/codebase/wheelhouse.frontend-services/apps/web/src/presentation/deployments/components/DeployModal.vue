<script lang="ts">
/** Defines a target and release bundle preselected for a new deployment session. */
export interface DeploySelection {
  readonly target: string;
  readonly release: string;
  /** `settings` opens at the confirm step, whose settings step takes the release's missing values. */
  readonly at?: "settings";
}

/** Defines the controlled deployment dialog and its initial selection. */
export interface DeployModalProps {
  /** The controlled dialog state. */
  readonly open: boolean;
  /** The selection applied on opening; each new session resets the workflow. */
  readonly selection?: DeploySelection | null;
}
</script>

<script setup lang="ts">
import { ReleaseSets } from "@/domain/deployments";
import { computed, ref, shallowRef, watch } from "vue";
import { ArrowLeft, Hammer, Rocket, ShieldCheck } from "lucide-vue-next";

import { Button } from "@wod-sdk-beta/fe/presentation/actions";
import { InertPill } from "@wod-sdk-beta/fe/presentation/display";
import { Alert, Spinner } from "@wod-sdk-beta/fe/presentation/feedback";
import {
  Field,
  SelectPicker,
  SelectPickerContent,
  SelectPickerItem,
  SelectPickerTrigger,
  SelectPickerValue,
  CheckboxField,
  TextInput,
  TypedConfirmField,
  useTypedConfirmation,
} from "@wod-sdk-beta/fe/presentation/forms";
import {
  Modal,
  ModalBody,
  ModalClose,
  ModalContent,
  ModalDescription,
  ModalFooter,
  ModalHeader,
  ModalTitle,
} from "@wod-sdk-beta/fe/presentation/overlays";

import {
  useCoveringFreeze,
  useDeploySettings,
  useDeploymentPromotions,
  useReleaseFacts,
  useDeploymentOutcome,
  useDeploymentTargets,
  useProductBranches,
  useProductCommits,
  useReleaseArtifacts,
  useRequestBuild,
  useStartDeployment,
  useTargetCheck,
  useTargetState,
} from "@/application/deployments";
import { useProducts } from "@/application/products";
import { useApiConnection } from "@/application/system";
import {
  DeployFreezes,
  DeploySettingsRules,
  JobStatus,
  RolloutProgress,
  SelfDeployRules,
  rollbackRisks,
  type DeploymentTarget,
  type ReleaseArtifact,
  type TargetCheck,
} from "@/domain/deployments";

import CheckResultList from "./CheckResultList.vue";
import DeploySettingsPanel from "./DeploySettingsPanel.vue";
import DevCheckPill from "./automation/DevCheckPill.vue";
import JobStatusBadge from "./JobStatusBadge.vue";
import DeploymentSteps from "./DeploymentSteps.vue";
import RolloutServicesTable from "./RolloutServicesTable.vue";
import ReleaseChangelog from "./automation/ReleaseChangelog.vue";
import { failureReason } from "@/integration/common";

/** Renders choose, confirm and follow stages for deploying one complete release bundle. */
defineOptions({ name: "DeployModal" });
const props = defineProps<DeployModalProps>();
const emit = defineEmits<{ "update:open": [open: boolean] }>();
const targets = useDeploymentTargets();
const releases = useReleaseArtifacts();
const check = useTargetCheck();
const start = useStartDeployment();
const step = ref<"choose" | "confirm" | "follow">("choose");
const target = ref("");
const release = ref("");
const jobId = ref<string | null>(null);
const readiness = shallowRef<TargetCheck | null>(null);
// A followed job was just submitted, so it starts queued.
const outcome = useDeploymentOutcome(jobId, () => (jobId.value ? JobStatus.Queued : null));
const selectedTarget = computed(() =>
  targets.data.value?.find((item) => item.id === target.value),
);
// Dev takes a build of any commit or branch; prod takes releases only.
const takesBuilds = computed(
  () => selectedTarget.value?.acceptsCandidates === true,
);
const available = computed(() =>
  (releases.data.value ?? []).filter(
    (item) =>
      item.product === selectedTarget.value?.product &&
      (takesBuilds.value || item.kind === "release"),
  ),
);
const skipDev = ref(false);
const system = useApiConnection();
/** Wheelhouse's own prod: promoted only with its ID typed and a reason (decision 64). */
const selfProd = computed(() => SelfDeployRules.isSelfProd(selectedTarget.value));
/** The deploy replaces the console this dialog runs in: it goes away for a minute and comes back. */
const replacesConsole = computed(() =>
  SelfDeployRules.replacesConsole(selectedTarget.value, system.environment.value),
);
/** The release preselected for a prod target: the newest one that passed dev. */
const preselected = ref<string | null>(null);
const branch = ref("main");
const requested = ref<string | null>(null);
const buildProduct = () =>
  takesBuilds.value ? (selectedTarget.value?.product ?? null) : null;
const { products } = useProducts();
/** A product built from several repositories (decision 70) builds a commit of one of them; a build joins the others'
 * newest releases as a candidate set. Empty for a product of one repository. */
const buildRepositories = computed(() => {
  const found = products.value.find((item) => item.slug === selectedTarget.value?.product);
  return found && found.repositories.length > 1 ? found.repositories : [];
});
/** For a product built from several repositories with no release set yet: why, since its primary repository serves the
 * front door and every set starts with its first release. */
const noSetYet = computed(() =>
  releases.data.value && buildRepositories.value.length && !available.value.length
    ? `No release set yet: ${buildRepositories.value[0]?.repository} serves the product's front door and has no release; the product's sets start with its first release.`
    : null,
);
/** The repositories the chosen release set does not hold yet, as people read them; empty for any other release. */
const notYet = computed(() => ReleaseSets.notYet(selectedRelease.value?.notYet));
/** The repository whose commits are listed; null for the primary one. */
const buildRepository = ref<string | null>(null);
const branches = useProductBranches(buildProduct, buildRepository);
const commits = useProductCommits(buildProduct, branch, buildRepository);
/** True when the product has no build workflow: unbuilt commits then offer no Build action. */
const cannotBuild = computed(() =>
  (commits.data.value ?? []).some((entry) => entry.canBuild === false),
);
const build = useRequestBuild();
// Local prod always needs the typed target ID; any prod needs it to skip the dev pass.
const typedNeeded = computed(
  () => Boolean(selectedTarget.value?.needsConfirmation) || skipDev.value,
);
/** The typed target ID: what the API receives as `confirm`, only while it is needed. */
const {
  typed,
  isConfirmed: confirmed,
  confirm: confirmation,
  reset: resetTyped,
} = useTypedConfirmation(() => target.value, { isNeeded: () => typedNeeded.value });
const typedLabel = computed(() =>
  selfProd.value
    ? "Type {expected} to promote Wheelhouse prod"
    : selectedTarget.value?.needsConfirmation && skipDev.value
      ? "Type {expected} to confirm"
      : selectedTarget.value?.needsConfirmation
        ? "Type {expected} to deploy prod to the local server"
        : "Type {expected} to deploy without a dev pass",
);
/** The freeze holding the chosen target: a deploy needs an override with a reason. */
const freeze = useCoveringFreeze(
  () => selectedTarget.value?.product,
  () => selectedTarget.value?.environment,
);
const overrideFreeze = ref(false);
const reason = ref("");
const isProd = computed(() => selectedTarget.value?.environment === "prod");
/** A reason is asked for on prod and wherever a freeze holds the target; it is required to override a freeze or to skip
 *  the dev pass. */
const asksReason = computed(() => isProd.value || Boolean(freeze.value));
const reasonNeeded = computed(
  () => (Boolean(freeze.value) && overrideFreeze.value) || skipDev.value || selfProd.value,
);
/** What the release declares that a prod deploy should weigh, read when the prod confirm step opens. */
const facts = useReleaseFacts(() => (step.value === "confirm" && isProd.value ? release.value : null));
const risks = computed(() => rollbackRisks(facts.data.value));
/** The dev-proven offers: one preselects a prod target's release, and the confirm step shows its dev check. */
const promotions = useDeploymentPromotions([], () => isProd.value);
const offer = computed(() =>
  promotions.data.value?.find((item) => item.prodTargetId === target.value && item.bundleId === release.value),
);
/** What prod runs now, read when its confirm step opens, so the changelog runs from it. */
const prodState = useTargetState(() => (step.value === "confirm" && isProd.value ? target.value : null));
const prodRuns = computed(() => prodState.data.value?.current?.release ?? null);
/** The settings the release takes on the target, read when the confirm step opens: required values no layer sets block
 *  the deploy, and a first deploy offers the optional ones too. */
const settings = useDeploySettings(
  () => (step.value === "confirm" ? target.value : null),
  () => (step.value === "confirm" ? release.value : null),
);
/** Whether a settings field's save is still on its way: the deploy waits for it. */
const settingsSaving = ref(false);
const prompted = computed(() => DeploySettingsRules.prompted(settings.data.value));
const entered = ref<Record<string, string>>({});
const secretKinds = ref<Record<string, boolean>>({});
const settingsBlock = computed(() => DeploySettingsRules.blocking(prompted.value, entered.value));
const canDeploy = computed(
  () =>
    canChoose.value &&
    confirmed.value &&
    (!freeze.value || overrideFreeze.value) &&
    (!reasonNeeded.value || reason.value.trim().length > 0) &&
    !settings.loading.value &&
    !settingsSaving.value &&
    settingsBlock.value.length === 0,
);
/** Whether the followed rollout still runs: before its first read, and while the target reports it pending. */
const following = computed(() => !outcome.data.value || outcome.pending.value);
/** The follow view's title by where the rollout stands; the services table names each version. */
const followTitle = computed(() =>
  RolloutProgress.title(outcome.data.value?.status, outcome.data.value?.serviceRollout),
);
/** Each service with its current and next version, from the runner's plan as the rollout moves it on. */
const serviceRows = computed(() =>
  RolloutProgress.rows(outcome.data.value?.serviceRollout, outcome.data.value?.status, outcome.data.value?.steps),
);
const servicesSummary = computed(() => RolloutProgress.summary(outcome.data.value?.serviceRollout));
const selectedRelease = computed(() =>
  available.value.find((item) => item.id === release.value),
);
const inventoryError = computed(
  () => targets.error.value ?? releases.error.value,
);
const canChoose = computed(() =>
  Boolean(selectedTarget.value && selectedRelease.value),
);
/** A selection opened at its settings goes to the confirm step once its target and release are known, once. */
const toSettings = ref(false);
watch(canChoose, (ready) => {
  if (ready && toSettings.value && step.value === "choose") step.value = "confirm";
  if (ready) toSettings.value = false;
}, { immediate: true });
const lockedFailure = computed(
  () =>
    outcome.data.value?.mutationStarted &&
    (outcome.data.value.status === JobStatus.Failed ||
      outcome.data.value.status === JobStatus.RollbackFailed),
);

/** Starts a fresh selection when the controlled dialog opens. */
watch(
  () => props.open,
  (open) => {
    if (!open) return;
    step.value = "choose";
    target.value = props.selection?.target ?? "";
    release.value = props.selection?.release ?? "";
    toSettings.value = props.selection?.at === "settings";
    jobId.value = null;
    readiness.value = null;
    resetTyped();
    skipDev.value = false;
    overrideFreeze.value = false;
    reason.value = "";
    requested.value = null;
    preselected.value = null;
    entered.value = {};
    secretKinds.value = {};
    check.reset();
    start.reset();
    build.reset();
    void releases.refetch();
  },
  { immediate: true },
);

/** Clears readiness whenever its exact target or release changes. */
watch([target, release], () => {
  readiness.value = null;
  resetTyped();
  skipDev.value = false;
  overrideFreeze.value = false;
  entered.value = {};
  secretKinds.value = {};
  check.reset();
});

/** A prod target starts on the newest release that passed dev, as Ready to promote offers it; the owner may pick an
 *  older one to roll back. A selection the dialog opened with is kept. */
watch(
  [selectedTarget, () => promotions.data.value, available],
  () => {
    if (step.value !== "choose" || release.value) return;
    const offered = SelfDeployRules.preselected(promotions.data.value, selectedTarget.value, available.value);
    if (!offered) return;
    release.value = offered;
    preselected.value = offered;
  },
  { immediate: true },
);

/** Formats an actual runner target for the environment picker. */
function targetLabel(item?: DeploymentTarget): string {
  return item ? `${item.product} · ${item.environment} · ${item.host}` : "";
}

/** Formats a catalog release without substituting a bundle identifier; a commit's build names its branch. */
function releaseLabel(item?: ReleaseArtifact): string {
  if (!item) return "";
  const label = ReleaseSets.text(item.release);
  if (item.kind === "candidate")
    return `${label} · ${item.branch ?? "commit"} build`;
  return label + (item.prerelease ? " (prerelease)" : "");
}

/** Selects a commit's existing build, re-reading the catalog when the build is newer than it. */
async function useBuild(buildId: string): Promise<void> {
  if (!available.value.some((item) => item.id === buildId))
    await releases.refetch();
  release.value = buildId;
}

/** Starts a build of a commit that has none; the build joins the catalog when its workflow finishes. */
async function requestBuild(commit: string): Promise<void> {
  const product = selectedTarget.value?.product;
  if (!product || build.loading.value) return;
  requested.value = commit;
  const result = await build.mutateAsync({ product, commit, repository: buildRepository.value });
  if (!result.ok) requested.value = null;
}

/** Changes targets and clears the incompatible bundle selection. */
function selectTarget(value: string | null): void {
  target.value = value ?? "";
  release.value = "";
  buildRepository.value = null;
}

/** Records readiness only if the inspected target and bundle remain selected. */
async function inspect(): Promise<void> {
  if (!selectedTarget.value || check.loading.value) return;
  const inspectedTarget = target.value;
  const inspectedRelease = release.value;
  const result = await check.mutateAsync({
    target: inspectedTarget,
    ...(inspectedRelease ? { release: inspectedRelease } : {}),
  });
  if (
    result.ok &&
    target.value === inspectedTarget &&
    release.value === inspectedRelease
  )
    readiness.value = result.value;
}

/** Enters confirmation only for a bundle belonging to the selected target's literal product. */
function confirmSelection(): void {
  if (canChoose.value) step.value = "confirm";
}

/** Submits the confirmed bundle — the settings step saved each value as it was given — and follows only an
 *  acknowledged submission. */
async function deploy(): Promise<void> {
  if (!canDeploy.value || start.loading.value || settingsSaving.value) return;
  const result = await start.mutateAsync({
    target: target.value,
    release: release.value,
    ...(confirmation.value !== undefined ? { confirm: confirmation.value } : {}),
    ...(skipDev.value ? { skipDevPass: true } : {}),
    ...(asksReason.value && reason.value.trim() ? { reason: reason.value.trim() } : {}),
    ...(freeze.value && overrideFreeze.value ? { overrideFreeze: true } : {}),
  });
  if (!result.ok) return;
  jobId.value = result.value.id;
  step.value = "follow";
}

/** Requests dismissal without interrupting an already submitted rollout. */
function close(open: boolean): void {
  if (start.loading.value) return;
  emit("update:open", open);
}
</script>

<template>
  <Modal
    :open="props.open"
    :can-dismiss-on-outside-click="!start.loading.value"
    :can-dismiss-on-escape="!start.loading.value"
    @update:open="close"
  >
    <!-- One height across the steps: the frame stays put while services and steps stream in; the body scrolls. -->
    <ModalContent size="lg" height="fixed">
      <!-- The choose step has no Cancel, and a full-screen phone panel has no outside to click. -->
      <ModalClose />
      <template v-if="step === 'choose'">
        <ModalHeader class="pr-8">
          <ModalTitle>Deploy a release</ModalTitle>
          <ModalDescription
            >Choose an environment and a published release, then check
            readiness.</ModalDescription
          >
        </ModalHeader>
        <ModalBody class="flex flex-col gap-4">
          <div
            v-if="targets.loading.value || releases.loading.value"
            class="flex justify-center py-6"
          >
            <Spinner label="Loading targets and releases" />
          </div>
          <Alert
            v-else-if="inventoryError"
            severity="danger"
            title="Couldn't load deployment inventory"
            :description="inventoryError.message"
          >
            <template #actions>
              <Button
                variant="soft"
                tone="danger"
                size="sm"
                @click="
                  targets.refetch();
                  releases.refetch();
                "
                >Retry</Button
              >
            </template>
          </Alert>
          <Alert
            v-else-if="!targets.data.value?.length"
            severity="info"
            title="No deployment targets"
            description="No deployment environment has been configured for this workspace."
          />
          <template v-else>
            <Field label="Environment">
              <SelectPicker
                :model-value="target || null"
                :is-disabled="check.loading.value"
                @update:model-value="selectTarget"
              >
                <SelectPickerTrigger aria-label="Environment">
                  <SelectPickerValue placeholder="Select an environment" />
                </SelectPickerTrigger>
                <SelectPickerContent>
                  <SelectPickerItem
                    v-for="item in targets.data.value"
                    :key="item.id"
                    :item-key="item.id"
                    :label="targetLabel(item)"
                  />
                </SelectPickerContent>
              </SelectPicker>
            </Field>
            <Field
              label="Release"
              :helper="
                target && !available.length
                  ? (noSetYet ?? 'No published release is available yet.')
                  : release && release === preselected
                    ? 'The newest release that passed dev; pick an older one to roll back.'
                    : notYet
                      ? `Not in this set yet: ${notYet}. Each joins a later set once it releases.`
                      : ''
              "
            >
              <SelectPicker
                :model-value="release || null"
                :is-disabled="!available.length || check.loading.value"
                @update:model-value="
                  (value: string | null) => (release = value ?? '')
                "
              >
                <SelectPickerTrigger aria-label="Release">
                  <SelectPickerValue placeholder="Select a published release" />
                </SelectPickerTrigger>
                <SelectPickerContent>
                  <SelectPickerItem
                    v-for="item in available"
                    :key="item.id"
                    :item-key="item.id"
                    :label="releaseLabel(item)"
                  />
                </SelectPickerContent>
              </SelectPicker>
            </Field>
            <details
              v-if="takesBuilds"
              class="rounded-xl border border-border p-4 text-sm"
            >
              <summary class="cursor-pointer font-medium">
                Deploy a commit
              </summary>
              <div class="mt-3 flex flex-col gap-3">
                <Field v-if="buildRepositories.length" label="Repository">
                  <SelectPicker
                    :model-value="buildRepository ?? buildRepositories[0]?.repository ?? null"
                    @update:model-value="
                      (value: string | null) => {
                        buildRepository = value === buildRepositories[0]?.repository ? null : value;
                        branch = 'main';
                      }
                    "
                  >
                    <SelectPickerTrigger aria-label="Repository">
                      <SelectPickerValue placeholder="Select a repository" />
                    </SelectPickerTrigger>
                    <SelectPickerContent>
                      <SelectPickerItem
                        v-for="item in buildRepositories"
                        :key="item.repository"
                        :item-key="item.repository"
                        :label="item.repository"
                      />
                    </SelectPickerContent>
                  </SelectPicker>
                </Field>
                <Field label="Branch">
                  <SelectPicker
                    :model-value="branch"
                    @update:model-value="
                      (value: string | null) => (branch = value ?? 'main')
                    "
                  >
                    <SelectPickerTrigger aria-label="Branch">
                      <SelectPickerValue placeholder="Select a branch" />
                    </SelectPickerTrigger>
                    <SelectPickerContent>
                      <SelectPickerItem
                        v-for="name in branches.data.value ?? [branch]"
                        :key="name"
                        :item-key="name"
                        :label="name"
                      />
                    </SelectPickerContent>
                  </SelectPicker>
                </Field>
                <Alert
                  v-if="commits.error.value || branches.error.value"
                  severity="warning"
                  title="Couldn't read commits"
                  :description="
                    (commits.error.value ?? branches.error.value)?.message ?? ''
                  "
                />
                <div v-else-if="commits.loading.value" class="py-2">
                  <Spinner size="sm" label="Reading commits" />
                </div>
                <p
                  v-else-if="cannotBuild"
                  class="text-xs text-muted-foreground"
                >
                  This product has no build workflow, so unbuilt commits cannot be built here.
                </p>
                <ul
                  v-if="!commits.error.value && !branches.error.value && !commits.loading.value"
                  class="flex flex-col divide-y divide-border"
                  aria-label="Commits"
                >
                  <li
                    v-for="entry in (commits.data.value ?? []).slice(0, 10)"
                    :key="entry.sha"
                    class="flex items-center gap-3 py-2"
                  >
                    <span class="flex min-w-0 flex-1 items-baseline gap-2">
                      <a
                        v-if="entry.url"
                        :href="entry.url"
                        target="_blank"
                        rel="noopener noreferrer"
                        class="shrink-0 font-mono text-xs text-primary hover:underline"
                        :title="`Open ${entry.sha.slice(0, 7)} on GitHub`"
                        >{{ entry.sha.slice(0, 7) }}</a
                      >
                      <span v-else class="shrink-0 font-mono text-xs">{{
                        entry.sha.slice(0, 7)
                      }}</span>
                      <span
                        class="min-w-0 truncate text-muted-foreground"
                        :title="entry.message"
                        >{{ entry.message }}</span
                      >
                    </span>
                    <Button
                      v-if="entry.buildId"
                      size="sm"
                      variant="outline"
                      tone="neutral"
                      @click="useBuild(entry.buildId)"
                      >Use build</Button
                    >
                    <Button
                      v-else-if="entry.canBuild !== false"
                      size="sm"
                      variant="soft"
                      tone="primary"
                      :is-loading="build.loading.value && requested === entry.sha"
                      :is-disabled="requested === entry.sha"
                      @click="requestBuild(entry.sha)"
                    >
                      <template #leading><Hammer :size="14" /></template>
                      {{ requested === entry.sha ? "Build requested" : "Build" }}
                    </Button>
                  </li>
                </ul>
                <Alert
                  v-if="build.error.value"
                  severity="danger"
                  title="Build refused"
                  :description="failureReason(build.error.value)"
                />
                <p v-else-if="requested" class="text-xs text-muted-foreground">
                  The build joins the release list when its workflow finishes.
                </p>
              </div>
            </details>
            <Alert
              v-if="freeze"
              severity="warning"
              title="Deploys here are frozen"
              :description="`${DeployFreezes.describe(freeze)}. Deploying needs an override with a reason.`"
            />
            <Alert
              v-if="check.error.value"
              severity="danger"
              title="Check unavailable"
              :description="failureReason(check.error.value)"
            />
            <div
              v-if="readiness"
              class="flex flex-col gap-3 rounded-xl border border-border p-4"
            >
              <p class="text-sm font-medium">
                {{
                  readiness.ok
                    ? "Ready to deploy"
                    : "Resolve failed checks before deploying"
                }}
              </p>
              <CheckResultList :check="readiness" />
            </div>
          </template>
        </ModalBody>
        <ModalFooter>
          <Button
            variant="outline"
            tone="neutral"
            :is-loading="check.loading.value"
            :is-disabled="!selectedTarget"
            @click="inspect"
          >
            <template #leading><ShieldCheck :size="16" /></template>
            Check readiness
          </Button>
          <Button
            variant="solid"
            tone="primary"
            :is-disabled="!canChoose || check.loading.value"
            @click="confirmSelection"
            >Continue</Button
          >
        </ModalFooter>
      </template>
      <template v-else-if="step === 'confirm'">
        <ModalHeader class="pr-8">
          <ModalTitle>Deploy to {{ target }}?</ModalTitle>
          <ModalDescription>
            The target pulls the release's images, replaces only the services
            it changes, and waits for their health and smoke checks. A replaced
            service restarts briefly.
          </ModalDescription>
        </ModalHeader>
        <ModalBody class="flex flex-col gap-4">
          <dl
            class="grid grid-cols-[auto_minmax(0,1fr)] gap-x-4 gap-y-3 rounded-xl border border-border p-4 text-sm"
          >
            <dt class="text-muted-foreground">Environment</dt>
            <dd>{{ targetLabel(selectedTarget) }}</dd>
            <dt class="text-muted-foreground">Release</dt>
            <dd class="font-mono break-words">{{ releaseLabel(selectedRelease) }}</dd>
            <template v-if="notYet">
              <dt class="text-muted-foreground">Not in it yet</dt>
              <dd>{{ notYet }}; each joins a later set once it releases.</dd>
            </template>
            <template v-if="offer">
              <dt class="text-muted-foreground">Dev check</dt>
              <dd><DevCheckPill :verification="offer.verification" :verifies="offer.verifies" :has-label="false" has-hold /></dd>
            </template>
            <dt class="text-muted-foreground">Readiness</dt>
            <dd>
              {{
                !readiness
                  ? "Not checked"
                  : readiness.ok
                    ? "Ready"
                    : "Failed checks; the runner refuses deployment"
              }}
            </dd>
          </dl>
          <Alert
            v-if="settings.error.value"
            severity="warning"
            title="Couldn't read the release's settings"
            :description="failureReason(settings.error.value)"
          />
          <p v-else-if="settings.loading.value" role="status" class="flex items-center gap-2 text-sm text-muted-foreground">
            <Spinner size="sm" />Reading the release's settings…
          </p>
          <DeploySettingsPanel
            v-else-if="settings.data.value"
            v-model:entered="entered"
            v-model:secrets="secretKinds"
            v-model:saving="settingsSaving"
            :settings="settings.data.value"
            :prompted="prompted"
            :target="target"
            :release="release"
            :is-disabled="start.loading.value"
          />
          <Alert
            v-if="selectedTarget?.self"
            severity="warning"
            :title="replacesConsole ? 'This replaces the console you are using' : 'This replaces a Wheelhouse console'"
            description="The console goes offline for about a minute while the host runner swaps it; products keep serving. This dialog reconnects and shows the outcome. A new console that fails its health or site check rolls back to the release running now."
          />
          <Alert
            v-if="facts.data.value?.rollbackCompatible === false && !selectedTarget?.self"
            severity="warning"
            title="Can't roll back automatically"
            description="This release does not declare that the previous images run on its schema. If the rollout fails after replacing containers, the target stays on it until you recover it by hand."
          />
          <p v-if="risks.length" class="flex flex-wrap gap-1.5" aria-label="Release risks">
            <InertPill v-for="risk in risks" :key="risk" variant="warning">{{ risk }}</InertPill>
          </p>
          <ReleaseChangelog
            v-if="isProd && selectedTarget && selectedRelease && selectedRelease.kind === 'release' && !prodState.loading.value"
            :key="`${prodRuns ?? ''}-${selectedRelease.release}`"
            :product="selectedTarget.product"
            :from="prodRuns === selectedRelease.release ? null : prodRuns"
            :to="selectedRelease.release"
            open
          />
          <template v-if="selectedTarget?.requiresDevPass">
            <p class="text-sm text-muted-foreground">
              Prod takes a release only after it succeeded on dev. Check
              readiness to see whether this one has.
            </p>
            <CheckboxField
              v-model="skipDev"
              label="Deploy without a dev pass"
              :disabled="start.loading.value"
            />
          </template>
          <template v-if="freeze">
            <Alert severity="warning" title="Deploys here are frozen" :description="DeployFreezes.describe(freeze)" />
            <CheckboxField
              v-model="overrideFreeze"
              label="Override the freeze"
              :disabled="start.loading.value"
            />
          </template>
          <Field
            v-if="asksReason"
            label="Reason"
            :helper="selfProd ? 'Required to promote Wheelhouse prod; kept on the deployment and in the audit trail' : reasonNeeded ? 'Required to override a freeze or skip the dev pass; kept on the deployment and in the audit trail' : 'Optional; kept on the deployment and in the audit trail'"
          >
            <TextInput
              v-model="reason"
              :disabled="start.loading.value"
              autocomplete="off"
              maxlength="300"
              placeholder="Why this deploy"
            />
          </Field>
          <TypedConfirmField
            v-if="typedNeeded"
            v-model="typed"
            :expected="target"
            :label="typedLabel"
            :is-read-only="start.loading.value"
          />
          <Alert
            v-if="!canChoose"
            severity="warning"
            description="The selected target or release is no longer available."
          />
          <Alert
            v-if="start.error.value"
            severity="danger"
            title="Deployment refused"
            :description="failureReason(start.error.value)"
          />
        </ModalBody>
        <ModalFooter>
          <Button
            variant="outline"
            tone="neutral"
            :is-disabled="start.loading.value"
            @click="step = 'choose'"
          >
            <template #leading><ArrowLeft :size="16" /></template>Back
          </Button>
          <Button
            variant="solid"
            tone="primary"
            :is-loading="start.loading.value"
            :is-disabled="!canDeploy"
            @click="deploy"
          >
            <template #leading><Rocket :size="16" /></template>Deploy
          </Button>
        </ModalFooter>
      </template>
      <template v-else>
        <ModalHeader class="pr-8">
          <ModalTitle>{{ followTitle }}</ModalTitle>
          <ModalDescription>{{
            following
              ? "Closing keeps the rollout running. Deployment history records its outcome."
              : "Deployment history keeps this outcome."
          }}</ModalDescription>
        </ModalHeader>
        <ModalBody class="flex flex-col gap-5">
          <div class="flex flex-col gap-1.5">
            <div role="status" class="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm">
              <JobStatusBadge v-if="outcome.data.value" :status="outcome.data.value.status" />
              <Spinner v-else size="sm" label="Waiting for the runner" />
              <span class="min-w-0 text-muted-foreground"
                ><span class="font-mono">{{ target }}</span> · deployment
                <span class="font-mono">{{ jobId?.slice(0, 8) }}</span></span
              >
            </div>
            <p v-if="outcome.data.value?.reason" class="text-sm text-muted-foreground">
              {{ outcome.data.value.reason }}
            </p>
          </div>
          <Alert
            v-if="outcome.error.value && replacesConsole"
            severity="info"
            title="Wheelhouse is restarting"
            description="The host runner is replacing this console. This dialog keeps asking and shows the outcome once the new console answers; reloading the page works too."
          />
          <Alert
            v-else-if="outcome.error.value"
            severity="warning"
            title="Outcome unavailable"
            :description="outcome.error.value.message"
          >
            <template #actions>
              <Button
                size="sm"
                variant="outline"
                tone="neutral"
                @click="outcome.refetch()"
                >Retry</Button
              >
            </template>
          </Alert>
          <Alert
            v-if="lockedFailure"
            severity="warning"
            description="The target stays locked until the owner inspects and reconciles it."
          />
          <Alert
            v-for="warning in outcome.data.value?.warnings ?? []"
            :key="warning"
            severity="warning"
            :description="warning"
          />
          <RolloutServicesTable
            v-if="serviceRows.length"
            :rows="serviceRows"
            :summary="servicesSummary"
          />
          <p v-else-if="following" class="text-sm text-muted-foreground">
            The services show once the target plans the rollout.
          </p>
          <div class="flex flex-col gap-2">
            <h3 class="text-sm font-semibold">Steps</h3>
            <DeploymentSteps v-if="outcome.data.value?.steps?.length" :steps="outcome.data.value.steps" />
            <p v-else class="text-sm text-muted-foreground">
              {{
                following
                  ? "Waiting for the target to start the rollout."
                  : "The target recorded no steps."
              }}
            </p>
          </div>
        </ModalBody>
        <ModalFooter
          ><Button variant="outline" tone="neutral" @click="close(false)"
            >Close</Button
          ></ModalFooter
        >
      </template>
    </ModalContent>
  </Modal>
</template>
