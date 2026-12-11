<script lang="ts">
import type { TargetOperations } from "@/application/targets";
import type { KnownSite } from "@/application/targets/TargetForms";
import type { Placement } from "@/domain/infrastructure";
import type { Server } from "@/domain/servers";
import type { InventoryTarget, SelfTarget } from "@/domain/targets";

/** Environment creation and editing for one product; the slug is fixed once the target exists. */
export interface TargetFormModalProps {
  readonly open: boolean;
  /** The product the environment belongs to. */
  readonly product: string;
  /** The target to edit, or null to add one. */
  readonly target: InventoryTarget | null;
  readonly servers: readonly Server[];
  readonly operations: Pick<TargetOperations, "create" | "update" | "remove">;
  /** The sites the product declares; the form lists each, and a public one answers on its baseline host. */
  readonly knownSites?: readonly KnownSite[];
  /** The product's placements, which name a private site's tailnet node. */
  readonly placements?: readonly Pick<Placement, "serverId" | "facts">[];
  /** The environments the product already has a target for; a new environment starts as the first it lacks. */
  readonly takenEnvironments?: readonly string[];
  /** The services the product's deploy.yml declares; the environment runs every one of them on its server. */
  readonly services?: readonly string[];
  /** What Wheelhouse derives for its own environments, read while one of them is open; null until it arrives. */
  readonly selfTarget?: SelfTarget | null;
}
</script>

<script setup lang="ts">
import { computed, ref, watch } from "vue";
import { Button } from "@wod-sdk-beta/fe/presentation/actions";
import { InertPill } from "@wod-sdk-beta/fe/presentation/display";
import { Alert } from "@wod-sdk-beta/fe/presentation/feedback";
import {
  Field,
  NumberInput,
  RowsField,
  SelectPicker,
  SelectPickerContent,
  SelectPickerItem,
  SelectPickerTrigger,
  SelectPickerValue,
  TextAreaInput,
  TextInput,
} from "@wod-sdk-beta/fe/presentation/forms";
import {
  Modal,
  ModalBody,
  ModalContent,
  ModalFooter,
  ModalHeader,
  ModalTitle,
  ModalSize,
} from "@wod-sdk-beta/fe/presentation/overlays";
import { useFieldArray, useFormDialogSession } from "@wod-sdk-beta/fe/forms-engine";
import { useAppForm } from "@/bootstrap/form";
import {
  firstFreeEnvironment,
  publicAddressOf,
  selfEnvironmentOf,
  selfSiteRowsOf,
  serverChoicesOf,
  SiteAliasRules,
  siteHostsOf,
  siteRowsOf,
  storedHostsOf,
  suggestedTargetSlug,
  tailnetNodeOf,
  targetFormOf,
  targetFormSchema,
  targetRequestOf,
  withSelfDefinition,
} from "@/application/targets/TargetForms";
import { SelfDeployRules } from "@/domain/deployments";
import { EnvironmentOrder, type DeploymentEnvironment } from "@/domain/targets";
import type { SiteHostRow } from "@/application/targets/TargetForms";
import { failureReason } from "@/integration/common";
import { DeleteConfirm } from "@/presentation/common/components";

/** Edits where an environment runs, which settings files its services read and which requests prove a rollout.
 * Shows, read-only, what the product declares: the services deploy.yml names (the environment runs each on the chosen
 * server) and its sites, one row each with the host it answers on. The host is the target's stored one, else a public
 * site's baseline host on the chosen server's public address, else a private site's tailnet node; nothing is typed, and
 * the derived hosts follow the environment and the server. A new environment starts as the first one the product
 * lacks, dev then prod. Wheelhouse's own environments (decision 64) take everything from what this console knows about
 * itself, all read-only: the control host as their only server, the consoles' network and folder, the settings file
 * the kit wrote and the console site on this console's hostname. */
defineOptions({ name: "TargetFormModal" });
const props = withDefaults(defineProps<TargetFormModalProps>(), {
  knownSites: () => [],
  placements: () => [],
  takenEnvironments: () => [],
  services: () => [],
  selfTarget: null,
});
const emit = defineEmits<{ "update:open": [open: boolean] }>();
defineSlots<{}>();

const environments = EnvironmentOrder;
const removeError = ref("");
/** Whether this is one of Wheelhouse's own environments, which Wheelhouse derives whole. */
const isSelf = computed(() => SelfDeployRules.isSelfProduct(props.product));
/** The servers the environment can run on: the control host alone for Wheelhouse's own. */
const serverChoices = computed(() => serverChoicesOf(props.product, props.servers));
const form = useAppForm({
  defaultValues: targetFormOf(null, props.product, null),
  schema: targetFormSchema,
  onSubmit: async (values) => {
    const body = targetRequestOf(values, props.product, !props.target);
    const result = props.target
      ? await props.operations.update(props.target.slug, body)
      : await props.operations.create(body);
    if (result.ok) emit("update:open", false);
    return result;
  },
});

/** The settings files a target's services read, a row each. @internal */
const settingRows = useFieldArray<Record<string, string | number>>(form, "settings");
/** The requests that prove a rollout, a row each. @internal */
const checkRows = useFieldArray<Record<string, string | number>>(form, "smokeChecks");
const SettingColumns = [
  { key: "service", label: "Service" },
  { key: "path", label: "Path on the host" },
] as const;
const CheckColumns = [
  { key: "service", label: "Service" },
  { key: "path", label: "Path" },
  { key: "status", label: "Status" },
] as const;
/** Each text column's example value, per list. @internal */
const SettingPlaceholders: Readonly<Record<string, string>> = { service: "api", path: "/srv/settings/product/api.json" };
const CheckPlaceholders: Readonly<Record<string, string>> = { service: "api", path: "/health" };

/** The site rows for an environment on a server: the product's sites with the host each answers on. @internal */
function rowsFor(environment: DeploymentEnvironment, server: string): SiteHostRow[] {
  if (isSelf.value) return selfSiteRowsOf(selfEnvironmentOf(props.selfTarget, environment), environment);
  return siteRowsOf(props.knownSites, storedHostsOf(props.target, environment, server), {
    product: props.product,
    environment,
    address: publicAddressOf(props.servers, server),
    node: (site) => tailnetNodeOf(props.product, site, server, environment, props.placements),
  });
}

/** Starts each session from the target being edited, or the first environment the product lacks on the first server,
 * once the opening update has set every prop. The sites are the hosts the rows show. */
useFormDialogSession(form, {
  open: () => props.open,
  initialValues: () => {
    const environment = props.target?.environment ?? firstFreeEnvironment(props.takenEnvironments);
    const values = targetFormOf(props.target, props.product, serverChoices.value[0]?.slug ?? null, environment);
    const derived = isSelf.value ? selfEnvironmentOf(props.selfTarget, values.environment) : null;
    return { ...(derived ? withSelfDefinition(values, derived) : values), sites: siteHostsOf(rowsFor(values.environment, values.server)) };
  },
  onOpen: () => {
    removeError.value = "";
    typedAliases.value = {};
  },
});

/** What the Site hosts show, and the form sends. */
const siteRows = computed(() => rowsFor(form.state.values.environment, form.state.values.server));

/** The aliases typed per site this session, as text; a site not typed in shows its stored aliases. */
const typedAliases = ref<Record<string, string>>({});
const aliasTextOf = (row: SiteHostRow): string => typedAliases.value[row.site] ?? row.aliases.join("\n");
/** The hosts to send: each row's host with the aliases typed or stored. */
const sentSites = computed(() => {
  const typed: Record<string, string[]> = {};
  for (const [site, text] of Object.entries(typedAliases.value)) typed[site] = SiteAliasRules.parse(text);
  return siteHostsOf(siteRows.value, typed);
});
/** What is wrong with each site's aliases, by site. */
const aliasErrors = computed(() => SiteAliasRules.errorsOf(sentSites.value));

/** Keeps the sent hosts as the rows show them: they follow the environment, the server, the sites deploy.yml declares
 * once it is read and the nodes a placement registers. */
watch(sentSites, (sites) => {
  if (!props.open) return;
  if (JSON.stringify(sites) !== JSON.stringify(form.state.values.sites)) form.setValue("sites", sites);
});

/** Keeps Wheelhouse's own environment on what it derives as the console's read arrives and the environment changes. */
watch(
  () => (isSelf.value ? selfEnvironmentOf(props.selfTarget, form.state.values.environment) : null),
  (derived) => {
    if (!props.open || !derived) return;
    const values = withSelfDefinition(form.state.values, derived);
    if (values.network !== form.state.values.network) form.setValue("network", values.network);
    if (values.root !== form.state.values.root) form.setValue("root", values.root);
    if (JSON.stringify(values.settings) !== JSON.stringify(form.state.values.settings)) form.setValue("settings", values.settings);
  },
);

/** Keeps a new target's slug following its environment until the owner types another. */
watch(
  () => form.state.values.environment,
  (environment, previous) => {
    if (props.target || !previous) return;
    if (form.state.values.slug === suggestedTargetSlug(props.product, previous))
      form.setValue("slug", suggestedTargetSlug(props.product, environment));
  },
);

/** Removes the environment from the inventory; what runs on its host stays until torn down there. */
async function remove(): Promise<void> {
  if (!props.target) return;
  removeError.value = "";
  const result = await props.operations.remove(props.target.slug);
  if (!result.ok) removeError.value = failureReason(result.failure);
  else emit("update:open", false);
}
</script>

<template>
  <Modal :open="open" @update:open="emit('update:open', $event)">
    <ModalContent :size="ModalSize.Lg">
      <ModalHeader>
        <ModalTitle>{{ target ? `Edit ${target.slug}` : "New environment" }}</ModalTitle>
      </ModalHeader>
      <form class="flex min-h-0 flex-1 flex-col" @submit="form.handleSubmit">
        <ModalBody class="flex flex-col gap-4">
          <div class="grid gap-4 sm:grid-cols-2">
            <form.Field name="environment" is-required v-slot="field">
              <Field label="Environment">
                <SelectPicker v-model="field.value"
                  ><SelectPickerTrigger aria-label="Environment"><SelectPickerValue /></SelectPickerTrigger
                  ><SelectPickerContent
                    ><SelectPickerItem v-for="value in environments" :key="value" :item-key="value" :label="value"
                  /></SelectPickerContent
                ></SelectPicker>
              </Field>
            </form.Field>
            <form.Field name="server" is-required v-slot="field">
              <Field
                label="Server"
                :helper="isSelf ? (serverChoices.length ? 'The control host' : 'Add the control host first') : ''"
              >
                <SelectPicker v-model="field.value"
                  ><SelectPickerTrigger aria-label="Server"
                    ><SelectPickerValue placeholder="Choose a server" /></SelectPickerTrigger
                  ><SelectPickerContent
                    ><SelectPickerItem
                      v-for="server in serverChoices"
                      :key="server.slug"
                      :item-key="server.slug"
                      :label="server.name"
                  /></SelectPickerContent
                ></SelectPicker>
              </Field>
            </form.Field>
          </div>
          <div v-if="props.services.length" class="flex flex-col gap-1.5">
            <span id="target-services-label" class="text-sm font-medium">Services</span>
            <ul role="list" aria-labelledby="target-services-label" class="flex flex-wrap gap-1.5">
              <li v-for="service in props.services" :key="service"><InertPill variant="outline" size="sm">{{ service }}</InertPill></li>
            </ul>
            <span class="text-xs text-muted-foreground">From deploy.yml: each one runs on the chosen server</span>
          </div>
          <form.Field v-if="!target" name="slug" is-required v-slot="field">
            <Field label="Slug" helper="Deployments know the environment by this; it never changes">
              <TextInput v-model="field.value" autocomplete="off" @blur="field.onBlur" />
            </Field>
          </form.Field>
          <!-- Every server's kit lays out the same network and folder, so Wheelhouse fills both. The target keeps the
               folder; each environment deploys into its own `<folder>/<product>-<environment>/`. Wheelhouse's own
               consoles take the control host's network. -->
          <div class="grid gap-4 sm:grid-cols-2">
            <form.Field name="network" v-slot="field">
              <Field label="Network" is-read-only :helper="isSelf ? 'The consoles\' network' : 'Set by the server kit'"
                ><TextInput v-model="field.value" autocomplete="off"
              /></Field>
            </form.Field>
            <form.Field name="root" v-slot="field">
              <Field label="Deploy folder" is-read-only helper="Each environment gets its own folder inside"
                ><TextInput v-model="field.value" autocomplete="off"
              /></Field>
            </form.Field>
          </div>
          <!-- Wheelhouse's own console reads the settings file the control host's kit wrote; nothing is typed. -->
          <fieldset v-if="isSelf" class="flex flex-col gap-2">
            <legend class="mb-1 text-sm font-medium">Host settings files</legend>
            <div
              v-for="setting in form.state.values.settings"
              :key="setting.service"
              class="grid items-start gap-2 sm:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]"
            >
              <Field is-read-only
                ><TextInput :model-value="setting.service" :aria-label="`Service ${setting.service}`" autocomplete="off"
              /></Field>
              <Field is-read-only helper="Written by the control host's kit"
                ><TextInput :model-value="setting.path" :aria-label="`Settings file of ${setting.service}`" autocomplete="off"
              /></Field>
            </div>
          </fieldset>
          <form.Field v-else name="settings" v-slot="list">
            <RowsField
              label="Host settings files (optional)"
              add-label="Add service"
              :columns="SettingColumns"
              :rows="settingRows.rows"
              :errors="list.errors"
              @add="settingRows.push({ service: '', path: '' })"
              @remove="settingRows.remove"
            >
              <template #cell="{ row, column, label }">
                <settingRows.Field :index="row.index" :name="column.key" v-slot="cell">
                  <Field class="min-w-0">
                    <TextInput
                      :model-value="String(cell.value ?? '')"
                      :aria-label="label"
                      :placeholder="SettingPlaceholders[column.key]"
                      autocomplete="off"
                      @update:model-value="cell.setValue($event ?? '')"
                      @blur="cell.onBlur"
                    />
                  </Field>
                </settingRows.Field>
              </template>
            </RowsField>
          </form.Field>
          <form.Field name="smokeChecks" v-slot="list">
            <RowsField
              label="Smoke checks"
              add-label="Add check"
              :columns="CheckColumns"
              :rows="checkRows.rows"
              :errors="list.errors"
              @add="checkRows.push({ service: '', path: '/health', status: 200 })"
              @remove="checkRows.remove"
            >
              <template #cell="{ row, column, label }">
                <checkRows.Field :index="row.index" :name="column.key" v-slot="cell">
                  <Field class="min-w-0">
                    <NumberInput
                      v-if="column.key === 'status'"
                      :model-value="Number(cell.value)"
                      :aria-label="label"
                      @update:model-value="cell.setValue($event ?? 0)"
                      @blur="cell.onBlur"
                    />
                    <TextInput
                      v-else
                      :model-value="String(cell.value ?? '')"
                      :aria-label="label"
                      :placeholder="CheckPlaceholders[column.key]"
                      autocomplete="off"
                      @update:model-value="cell.setValue($event ?? '')"
                      @blur="cell.onBlur"
                    />
                  </Field>
                </checkRows.Field>
              </template>
            </RowsField>
          </form.Field>
          <!-- The product declares its sites and Wheelhouse derives their hosts (decisions 47, 68), so nothing is typed. -->
          <fieldset class="flex flex-col gap-2">
            <legend class="mb-1 text-sm font-medium">Site hosts</legend>
            <div
              v-if="siteRows.length"
              class="grid gap-2 text-xs text-muted-foreground max-sm:hidden sm:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]"
              aria-hidden="true"
            >
              <span>Site</span><span>Host</span>
            </div>
            <div
              v-for="row in siteRows"
              :key="row.site"
              class="grid items-start gap-2 sm:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]"
            >
              <Field is-read-only
                ><TextInput :model-value="row.site" :aria-label="`Site ${row.site}`" autocomplete="off"
              /></Field>
              <Field is-read-only :helper="row.note ?? ''"
                ><TextInput
                  :model-value="row.host || row.node || ''"
                  :aria-label="`Host of ${row.site}`"
                  placeholder="Not set yet"
                  autocomplete="off"
              /></Field>
              <Field
                v-if="row.host && !isSelf"
                class="sm:col-start-2"
                :label="`Aliases of ${row.site} (optional)`"
                :helper="aliasErrors[row.site] ? '' : 'One host per line or comma-separated. Each alias needs a DNS record pointing at the server and gets its own certificate.'"
                :error="aliasErrors[row.site] ?? ''"
                ><TextAreaInput
                  :model-value="aliasTextOf(row)"
                  :rows="2"
                  :aria-label="`Aliases of ${row.site}`"
                  placeholder="files.tenant.example"
                  @update:model-value="typedAliases = { ...typedAliases, [row.site]: String($event ?? '') }"
              /></Field>
              <p v-else-if="row.aliases.length" class="text-xs text-muted-foreground sm:col-start-2">
                Also answers on {{ row.aliases.join(", ") }}
              </p>
            </div>
            <p v-if="!siteRows.length" class="text-sm text-muted-foreground">No sites known yet</p>
          </fieldset>
          <Alert
            v-if="removeError || form.state.submitError"
            severity="danger"
            :description="removeError || failureReason(form.state.submitError)"
          />
        </ModalBody>
        <ModalFooter class="sm:justify-between">
          <DeleteConfirm
            v-if="target"
            label="Remove environment"
            :question="`Remove ${target.slug}?`"
            :on-confirm="remove"
          />
          <span v-else class="max-sm:hidden" />
          <span class="flex flex-col-reverse gap-2 sm:flex-row">
            <Button type="button" variant="outline" tone="neutral" @click="emit('update:open', false)">Cancel</Button>
            <Button type="submit" :is-loading="form.state.isSubmitting">{{ target ? "Save" : "Add environment" }}</Button>
          </span>
        </ModalFooter>
      </form>
    </ModalContent>
  </Modal>
</template>
