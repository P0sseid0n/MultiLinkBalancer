<script>
  // Tela do download acelerado.
  import PageHeader from '../../components/PageHeader.svelte';
  import DownloadPanel from './DownloadPanel.svelte';

  let { onBack } = $props();
</script>

<PageHeader title="Download acelerado" {onBack} />
<DownloadPanel />
